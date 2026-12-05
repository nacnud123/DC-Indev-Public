using DCI.Core;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.GameEntity;

public partial class Player
{
    private void HandleInput()
    {
        if (Input.IsTogglingFly && GameContext.Current.IsCreative)
        {
            IsFlying = !IsFlying;
            if (IsFlying)
            {
                // Toggling flight zeroes vertical speed and resets fall tracking, so no momentum or fall damage carries over
                Velocity = new Vector3(Velocity.X, 0, Velocity.Z);
                mFallDistance = 0f;
            }
        }

        if (Vehicle != null && Input.IsSneaking)
        {
            var left = Vehicle;
            Dismount();
            OnDismounted?.Invoke(left);
            return;
        }
        
        IsSprinting = Input.IsSprinting && !Input.IsSneaking;
        IsSneaking = Input.IsSneaking && !IsFlying;
    }

    /// <summary>Turns the 4 movement keys into acceleration rotated by camera yaw, normalised only past unit length so diagonals aren't faster</summary>
    private Vector3 ApplyMoveInput(Vector3 motion, float accel)
    {
        float strafe = 0f, forward = 0f;

        if (Input.IsMovingForward) forward += 1f;
        if (Input.IsMovingBack) forward -= 1f;
        if (Input.IsMovingRight) strafe += 1f;
        if (Input.IsMovingLeft) strafe -= 1f;

        if (IsSneaking)
        {
            strafe *= SNEAK_INPUT_SCALE;
            forward *= SNEAK_INPUT_SCALE;
        }

        float lenSq = strafe * strafe + forward * forward;
        if (lenSq < 1e-4f)
            return motion;

        float len = MathF.Sqrt(lenSq);
        if (len < 1f)
            len = 1f;

        float scale = accel / len;
        strafe *= scale;
        forward *= scale;

        float yaw = float.DegreesToRadians(Camera.Yaw);
        float cos = MathF.Cos(yaw), sin = MathF.Sin(yaw);

        motion.X += forward * cos - strafe * sin;
        motion.Z += forward * sin + strafe * cos;
        return motion;
    }

    private void ResolveEntityCollisions(World world)
    {
        if (Vehicle != null)
            return;

        var box = GetBoundingBox();
        foreach (var other in world.Entities)
        {
            if (other == this || other == Vehicle || !other.IsPhysicallySolid)
                continue;

            var otherBox = other.GetBoundingBox();
            if (!box.Intersects(otherBox))
                continue;

            float overlapX = MathF.Min(box.Max.X, otherBox.Max.X) - MathF.Max(box.Min.X, otherBox.Min.X);
            float overlapZ = MathF.Min(box.Max.Z, otherBox.Max.Z) - MathF.Max(box.Min.Z, otherBox.Min.Z);

            Vector3 push = overlapX < overlapZ
                ? new Vector3((base.Position.X < other.Position.X ? -1f : 1f) * overlapX, 0f, 0f)
                : new Vector3(0f, 0f, (base.Position.Z < other.Position.Z ? -1f : 1f) * overlapZ);
            if (other is { CurrentAI: not null, IsAlive: true })
                push *= World.PLAYER_PUSH_SHARE;

            // Through block collision, so a mob against a wall can't shove the player into it
            var moved = Physics.MoveWithCollision(world, box, push);
            base.Position += moved;
            box = box.Offset(moved);
        }
    }

    /// <summary>Climbing checks the single block at the feet's floored X and Z, with no radius or head check</summary>
    private bool IsOnLadder(World world)
    {
        var box = GetBoundingBox();
        int bx = (int)MathF.Floor(base.Position.X), bz = (int)MathF.Floor(base.Position.Z);
        int by = (int)MathF.Floor(box.Min.Y);
        return world.GetBlock(bx, by, bz) == BlockType.Ladder;
    }

    private void TickFlying(World world)
    {
        const float dt = TickSystem.TICK_DURATION;
        float speed = IsSprinting ? FLY_SPEED * FLY_SPRINT_MULTIPLIER : FLY_SPEED;

        Vector3 dir = Vector3.Zero;
        Vector3 forward = Camera.Front with { Y = 0 };
        Vector3 right = Camera.Right with { Y = 0 };

        if (forward.LengthSquared() > 0.001f) forward = Vector3.Normalize(forward);
        if (right.LengthSquared() > 0.001f) right = Vector3.Normalize(right);

        if (Input.IsMovingForward) dir += forward;
        if (Input.IsMovingBack) dir -= forward;
        if (Input.IsMovingRight) dir += right;
        if (Input.IsMovingLeft) dir -= right;

        if (dir.LengthSquared() > 0f)
            dir = Vector3.Normalize(dir);

        Vector3 movement = dir * speed * dt;

        if (Input.IsJumpHeld)
            movement.Y += speed * dt;

        if (Input.IsDescending || Input.IsSneaking)
            movement.Y -= speed * dt;

        Vector3 actual = Physics.MoveWithCollision(world, GetBoundingBox(), movement);
        base.Position += actual;
        IsOnGround = Physics.IsOnGround(world, GetBoundingBox());
        Velocity = Vector3.Zero;
        HorizontalSpeed = MathF.Sqrt(actual.X * actual.X + actual.Z * actual.Z) / dt;
    }

    /// <summary>Walking order: ground friction, jump, input acceleration, move with collisions, then gravity and drag</summary>
    private void TickWalking(World world)
    {
        const float dt = TickSystem.TICK_DURATION;

        // Friction comes from the ground state before moving, so leaving a ledge still gets ground friction
        float friction = AIR_FRICTION;
        float groundSpeed = 1f;
        if (IsOnGround)
        {
            var ground = BlockUnderFeet(world);
            friction = BlockRegistry.GetSlipperiness(ground) * AIR_FRICTION;
            groundSpeed = BlockRegistry.GetWalkSpeedMultiplier(ground);
        }

        float accel = IsOnGround
            ? GROUND_ACCEL * (ACCEL_FRICTION_NORM / (friction * friction * friction))
            : AIR_ACCEL;

        if (IsOnGround && IsSprinting)
            accel *= SPRINT_ACCEL_MULT;

        if (IsSlowedDown)
            accel *= 0.4f;

        accel *= groundSpeed;

        // Velocity is blocks per second everywhere else; the maths below is per tick
        Vector3 motion = Velocity * dt;

        bool wasOnGround = IsOnGround;

        if (Input.IsJumpPressed && IsOnGround)
        {
            motion.Y = IsSlowedDown ? SLOWED_JUMP_MOTION : JUMP_MOTION;

            if (IsSprinting && Input.HasMovement)
            {
                float yaw = float.DegreesToRadians(Camera.Yaw);
                motion.X += MathF.Cos(yaw) * SPRINT_JUMP_KICK;
                motion.Z += MathF.Sin(yaw) * SPRINT_JUMP_KICK;
            }

            IsOnGround = false;
        }

        motion = ApplyMoveInput(motion, accel);

        bool onLadder = IsOnLadder(world);
        if (onLadder)
        {
            mFallDistance = 0f;
            motion.X = Math.Clamp(motion.X, -0.15f, 0.15f);
            motion.Z = Math.Clamp(motion.Z, -0.15f, 0.15f);
            if (motion.Y < -0.15f) motion.Y = -0.15f;
            if (IsSneaking && motion.Y < 0f) motion.Y = 0f;
        }

        float preCollisionMotionY = motion.Y;
        float step = wasOnGround ? Physics.STEP_HEIGHT : 0f;
        float feetBefore = base.Position.Y;

        if (wasOnGround && Physics.TryLiftOutOfGround(world, GetBoundingBox(), out float lift))
            base.Position += new Vector3(0f, lift, 0f);

        Vector3 actual = Physics.MoveWithCollision(world, GetBoundingBox(), motion, step, IsSneaking && wasOnGround);
        base.Position += actual;

        float climbed = base.Position.Y - feetBefore;
        if (STEP_SMOOTH_SPEED > 0f && wasOnGround && climbed > 0.01f && motion.Y <= 0f)
        {
            float before = mStepSmoothOffset;
            mStepSmoothOffset = MathF.Min(mStepSmoothOffset + climbed, Physics.STEP_HEIGHT);

            // The offset eases this rise, so interpolation mustn't as well or the camera dips
            mPrevPosition.Y += mStepSmoothOffset - before;
        }

        if (MathF.Abs(actual.Y) < MathF.Abs(motion.Y) * 0.99f)
        {
            if (motion.Y < 0)
                IsOnGround = true;

            motion.Y = 0f;
        }
        else
        {
            IsOnGround = Physics.IsOnGround(world, GetBoundingBox());
        }

        if (wasOnGround && !IsOnGround)
        {
            mIsTrackingJump = true;
            mJumpTakeoffY = feetBefore;
            mJumpPeakY = feetBefore;
        }
        else if (mIsTrackingJump)
        {
            mJumpPeakY = MathF.Max(mJumpPeakY, base.Position.Y);
            if (IsOnGround)
            {
                mIsTrackingJump = false;
            }
        }

        // Running into a wall stops the motion into it, so it can't build up and fling the player when the wall ends
        bool collidedHorizontally = MathF.Abs(actual.X) < MathF.Abs(motion.X) * 0.99f || MathF.Abs(actual.Z) < MathF.Abs(motion.Z) * 0.99f;
        if (MathF.Abs(actual.X) < MathF.Abs(motion.X) * 0.99f) motion.X = 0f;
        if (MathF.Abs(actual.Z) < MathF.Abs(motion.Z) * 0.99f) motion.Z = 0f;

        // Pushing into a ladder's wall each tick becomes an upward nudge, which is how climbing works
        if (onLadder && collidedHorizontally)
            motion.Y = 0.2f;

        // Gravity and drag apply after the move, so a jump's first tick travels the full impulse
        motion.Y -= IsSlowedDown ? GRAVITY_PER_TICK * 0.15f : GRAVITY_PER_TICK;
        motion.Y *= VERTICAL_DRAG;

        float terminal = IsSlowedDown ? 0.15f : Physics.TERMINAL_VEL * dt;
        if (motion.Y < -terminal)
            motion.Y = -terminal;

        motion.X *= friction;
        motion.Z *= friction;

        Velocity = motion / dt;

        TrackFallAndSteps(world, actual, preCollisionMotionY, wasOnGround, dt);
    }

    /// <summary>Swimming: weak gravity, heavy drag on every axis and weak input; drag alone sets the top speed</summary>
    private void TickFluid(World world, float drag)
    {
        const float dt = TickSystem.TICK_DURATION;

        mFallDistance = 0f;
        Vector3 motion = Velocity * dt;
        bool wasOnGround = IsOnGround;

        motion = ApplyMoveInput(motion, FLUID_ACCEL);

        var fluid = IsInLava ? BlockType.Lava : BlockType.Water;
        var flow = BlockFluid.FlowDirection(world,
            (int)MathF.Floor(base.Position.X),
            (int)MathF.Floor(base.Position.Y),
            (int)MathF.Floor(base.Position.Z),
            fluid);

        motion += flow * BlockFluid.FLOW_PUSH_PER_TICK;

        if (Input.IsJumpHeld)
            motion.Y += FLUID_SWIM_MOTION;

        if (Input.IsDescending || Input.IsSneaking)
            motion.Y -= FLUID_SWIM_MOTION;

        Vector3 actual = Physics.MoveWithCollision(world, GetBoundingBox(), motion);
        base.Position += actual;

        bool blockedHorizontally = MathF.Abs(actual.X) < MathF.Abs(motion.X) * 0.99f
                                   || MathF.Abs(actual.Z) < MathF.Abs(motion.Z) * 0.99f;

        if (MathF.Abs(actual.Y) < MathF.Abs(motion.Y) * 0.99f)
        {
            if (motion.Y < 0)
                IsOnGround = true;

            motion.Y = 0f;
        }
        else
        {
            IsOnGround = Physics.IsOnGround(world, GetBoundingBox());
        }

        motion *= drag;
        motion.Y -= FLUID_GRAVITY;

        if (blockedHorizontally && Input.IsJumpHeld)
            motion.Y = FLUID_LEDGE_HOP;

        Velocity = motion / dt;

        TrackFallAndSteps(world, actual, 0f, wasOnGround, dt);
    }

    /// <summary>After moving: fall damage, walk distance, and a footstep for every whole block walked</summary>
    private void TrackFallAndSteps(World world, Vector3 actual, float preCollisionMotionY, bool wasOnGround, float dt)
    {
        if (IsOnGround && !wasOnGround)
        {
            if (mFallDistance > 0f)
            {
                Fall(world, mFallDistance);
            }

            mFallDistance = 0f;
        }
        else if (IsOnGround)
        {
            mFallDistance = 0f;
        }
        else if (preCollisionMotionY < 0f)
        {
            // Accumulates only while falling, using the motion before collision so a landing tick isn't undercounted
            mFallDistance += -preCollisionMotionY;
        }

        float horizontal = MathF.Sqrt(actual.X * actual.X + actual.Z * actual.Z);
        HorizontalSpeed = horizontal / dt;

        // 0.6 makes one unit of walk distance about one block; the bob is tuned to it
        mWalkDistance += horizontal * 0.6f;

        if (!IsOnGround || horizontal < 0.001f)
            return;

        if (mWalkDistance <= mNextStepDistance)
            return;

        mNextStepDistance = (int)mWalkDistance + 1;

        var bx = (int)MathF.Floor(base.Position.X);
        var by = (int)MathF.Floor(base.Position.Y - 0.05f);
        var bz = (int)MathF.Floor(base.Position.Z);

        var below = world.GetBlock(bx, by, bz);
        GameContext.Current.AudioManager.PlayBlockContactSound(BlockRegistry.GetBlockBreakMaterial(below));
        BlockRegistry.Get(below).OnEntityWalking(world, bx, by, bz, GameContext.Current.GameRandom);
    }

}
