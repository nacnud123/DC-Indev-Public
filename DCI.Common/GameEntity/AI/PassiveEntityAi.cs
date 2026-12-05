using DCI.Terrain;

namespace DCI.GameEntity.AI;

/// <summary>Passive AI: alternates between idling and wandering toward bright, grassy spots on a timer</summary>
public class PassiveEntityAi : EntityAi
{
    private enum State
    {
        Idle,
        Wandering
    }

    private const int IDLE_TICKS = 60;
    private const int WANDER_TICKS = 160;
    private const int PATH_RECALC_TICKS = 20;
    private const int WANDER_RADIUS = 10;
    private const int WANDER_Y_RANGE = 4;
    private const int WANDER_SAMPLES = 200;
    private const int RANDOM_REWANDER_CHANCE = 100;
    private const float FLUID_JUMP_CHANCE = 0.8f;

    private const int FLEE_TICKS = 60;
    private const float FLEE_SPEED_MULT = 1.8f;
    private const int FLEE_MIN_DIST = 6, FLEE_MAX_DIST = 12, FLEE_SAMPLES = 30;
    private const int KNOCKBACK_TICKS = 6;

    private const float SWIM_UP_SPEED = 2.5f;
    private const float SHORE_CLIMB_SPEED = 6f;
    private const int SHORE_RADIUS = 12;
    private const int SHORE_RESCAN_TICKS = 20;

    private State mCurrentState = State.Idle;
    private int mFleeTicks;
    private int mKnockbackTicks;
    private int mShoreScanTimer;
    private Vector3i? mShore;

    public override bool IsFleeing => mFleeTicks > 0;

    public PassiveEntityAi(Entity entity) : base(entity) { }

    public override void Tick(World world)
    {
        if (mWasHurt)
        {
            mWasHurt = false;
            mFleeTicks = FLEE_TICKS;
            mKnockbackTicks = KNOCKBACK_TICKS;
            PickFleeTarget(world);
        }

        if (mKnockbackTicks > 0)
        {
            mKnockbackTicks--;
            return;
        }

        if (IsInFluid(world))
        {
            TickSwimming(world);
            FaceMovementDirection();
            return;
        }

        mShore = null;
        if (mFleeTicks > 0)
        {
            mFleeTicks--;
            TickFleeing(world);
            FaceMovementDirection();
            return;
        }

        mStateTimer--;
        UpdateState(world);
        ExecuteState(world);
        FaceMovementDirection();
    }

    /// <summary>Straight at the nearest dry floor, no path finding (paths from inside water usually fail)</summary>
    private void TickSwimming(World world)
    {
        if (--mShoreScanTimer <= 0 || mShore == null)
        {
            mShoreScanTimer = SHORE_RESCAN_TICKS;
            mShore = FindNearestShore(world);
        }

        var v = mParentEntity.Velocity;
        float speed = mParentEntity.WalkSpeed * (mFleeTicks > 0 ? FLEE_SPEED_MULT : 1f);
        if (mFleeTicks > 0)
            mFleeTicks--;

        if (mShore is { } shore)
        {
            var to = new Vector3(shore.X + 0.5f - mParentEntity.Position.X, 0f, shore.Z + 0.5f - mParentEntity.Position.Z);
            if (to.LengthSquared() > 0.01f)
            {
                to = Vector3.Normalize(to);
                v.X = to.X * speed;
                v.Z = to.Z * speed;
            }
        }
        else
        {
            v.X = 0f;
            v.Z = 0f;
        }

        // Swim up most ticks, and a bigger push when against the bank so it climbs out
        if (mParentEntity.HasCollidedHorizontally)
            v.Y = SHORE_CLIMB_SPEED;
        else if (mRandom.NextSingle() < FLUID_JUMP_CHANCE)
            v.Y = MathF.Max(v.Y, SWIM_UP_SPEED);

        mParentEntity.Velocity = v;

        // Out of the water it should pick a fresh target, not resume a stale path
        mCurrentState = State.Idle;
        mStateTimer = Math.Min(mStateTimer, 20);
        mCurrentPath = null;
    }

    private Vector3i? FindNearestShore(World world)
    {
        int ox = (int)MathF.Floor(mParentEntity.Position.X);
        int oy = (int)MathF.Floor(mParentEntity.Position.Y);
        int oz = (int)MathF.Floor(mParentEntity.Position.Z);

        for (int r = 1; r <= SHORE_RADIUS; r++)
        {
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    if (Math.Abs(dx) != r && Math.Abs(dz) != r)
                        continue;

                    int x = ox + dx, z = oz + dz;
                    int y = FindGroundLevel(world, x, z);
                    if (y >= 0 && Math.Abs(y - oy) <= 3 && IsDryFloor(world, x, y, z))
                        return new Vector3i(x, y, z);
                }
            }
        }

        return null;
    }

    private static bool IsDryFloor(World world, int x, int y, int z)
    {
        var below = world.GetBlock(x, y - 1, z);
        return below != BlockType.Water && below != BlockType.Lava;
    }

    private void TickFleeing(World world)
    {
        mPathRecalculateTimer--;
        if (mCurrentPath is not { Count: > 0 } || mPathRecalculateTimer <= 0)
        {
            mPathRecalculateTimer = PATH_RECALC_TICKS;
            PickFleeTarget(world);
        }

        float speed = mParentEntity.WalkSpeed * FLEE_SPEED_MULT;
        if (mCurrentPath is { Count: > 0 })
        {
            MoveTowardTarget(world, speed, allowRewander: false);
            return;
        }

        var away = AwayFromNearestPlayer(world);
        mParentEntity.SetWalkVelocity(away.X * speed, mParentEntity.Velocity.Y, away.Z * speed);
        if (mParentEntity.IsOnGround && ShouldJump(world, away.X, away.Z))
            mParentEntity.Velocity = mParentEntity.Velocity with { Y = Physics.JUMP_VEL };
    }

    private Vector3 AwayFromNearestPlayer(World world)
    {
        var player = world.NearestPlayerTo(mParentEntity.Position);
        var away = player != null ? mParentEntity.Position - player.Position : Vector3.Zero;
        away.Y = 0f;
        if (away.LengthSquared() < 0.01f)
        {
            float angle = mRandom.NextSingle() * MathF.Tau;
            away = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle));
        }

        return Vector3.Normalize(away);
    }

    private void PickFleeTarget(World world)
    {
        var away = AwayFromNearestPlayer(world);
        float baseAngle = MathF.Atan2(away.Z, away.X);
        var player = world.NearestPlayerTo(mParentEntity.Position);
        int oy = (int)MathF.Floor(mParentEntity.Position.Y);

        Vector3i? best = null;
        float bestScore = float.MinValue;
        for (int i = 0; i < FLEE_SAMPLES; i++)
        {
            float angle = baseAngle + (mRandom.NextSingle() - 0.5f) * (MathF.PI * 2f / 3f);
            float dist = FLEE_MIN_DIST + mRandom.NextSingle() * (FLEE_MAX_DIST - FLEE_MIN_DIST);
            int x = (int)MathF.Floor(mParentEntity.Position.X + MathF.Cos(angle) * dist);
            int z = (int)MathF.Floor(mParentEntity.Position.Z + MathF.Sin(angle) * dist);
            int y = FindGroundLevel(world, x, z);
            if (y < 0 || Math.Abs(y - oy) > WANDER_Y_RANGE || !IsDryFloor(world, x, y, z))
                continue;

            float score = player != null ? Vector3.DistanceSquared(new Vector3(x, y, z), player.Position) : dist;
            if (score > bestScore)
            {
                bestScore = score;
                best = new Vector3i(x, y, z);
            }
        }

        mCurrentPath = null;
        if (best == null)
            return;

        mCurrentTarget = best;
        RecalculatePath(world);
    }

    protected override void OnStuck()
    {
        if (mCurrentState == State.Wandering)
            mStateTimer = 0;
    }

    private void UpdateState(World world)
    {
        switch (mCurrentState)
        {
            case State.Idle:
                if (mStateTimer <= 0)
                {
                    mCurrentState = State.Wandering;
                    mStateTimer = WANDER_TICKS;
                    PickWanderTarget(world);
                }
                break;

            case State.Wandering:
                if (mStateTimer <= 0 || ReachedTarget() || mCurrentPath is { Count: 0 })
                {
                    mCurrentState = State.Idle;
                    mStateTimer = IDLE_TICKS;
                    mCurrentPath = null;
                }
                break;
        }
    }

    private void ExecuteState(World world)
    {
        switch (mCurrentState)
        {
            case State.Idle:
                mParentEntity.SetWalkVelocity(0, mParentEntity.Velocity.Y, 0);
                break;

            case State.Wandering:
                MoveTowardTarget(world, mParentEntity.WalkSpeed);
                break;
        }
    }

    /// <summary>Samples WANDER_SAMPLES spots nearby, paths to the best scoring reachable one, or idles if none</summary>
    private void PickWanderTarget(World world)
    {
        int ox = (int)MathF.Floor(mParentEntity.Position.X);
        int oy = (int)MathF.Floor(mParentEntity.Position.Y);
        int oz = (int)MathF.Floor(mParentEntity.Position.Z);

        Vector3i bestTarget = default;
        float bestScore = float.MinValue;
        bool found = false;

        for (int i = 0; i < WANDER_SAMPLES; i++)
        {
            int rx = ox + mRandom.Next(-WANDER_RADIUS, WANDER_RADIUS + 1);
            int rz = oz + mRandom.Next(-WANDER_RADIUS, WANDER_RADIUS + 1);
            int ry = FindGroundLevel(world, rx, rz);

            if (ry == -1 || MathF.Abs(ry - oy) > WANDER_Y_RANGE || !IsDryFloor(world, rx, ry, rz))
                continue;

            float score = ScoreWanderPosition(world, rx, ry, rz);
            if (score > bestScore)
            {
                bestScore = score;
                bestTarget = new Vector3i(rx, ry, rz);
                found = true;
            }
        }

        if (!found)
        {
            mCurrentState = State.Idle;
            return;
        }

        mCurrentTarget = bestTarget;
        RecalculatePath(world);

        if (mCurrentPath == null || mCurrentPath.Count == 0)
            mCurrentState = State.Idle;
    }

    private float ScoreWanderPosition(World world, int x, int y, int z)
    {
        if (world.GetBlock(x, y - 1, z) == BlockType.Grass)
            return 10f;

        int light = Math.Max(world.GetSkyLight(x, y, z), world.GetBlockLight(x, y, z));
        return light / 15f - 0.5f;
    }

    /// <summary>Moves along mCurrentPath toward mCurrentTarget, sometimes giving up early so wandering looks less mechanical</summary>
    private void MoveTowardTarget(World world, float speed, bool allowRewander = true)
    {
        if (allowRewander && mRandom.Next(RANDOM_REWANDER_CHANCE) == 0)
        {
            PickWanderTarget(world);
            return;
        }

        if (allowRewander && --mPathRecalculateTimer <= 0)
        {
            mPathRecalculateTimer = PATH_RECALC_TICKS;
            RecalculatePath(world);
        }

        if (mCurrentPath == null || mCurrentPath.Count == 0)
        {
            mParentEntity.SetWalkVelocity(0, mParentEntity.Velocity.Y, 0);
            return;
        }

        Vector3i waypoint = mCurrentPath.Peek();

        float dx = waypoint.X + 0.5f - mParentEntity.Position.X;
        float dz = waypoint.Z + 0.5f - mParentEntity.Position.Z;
        float dist = MathF.Sqrt(dx * dx + dz * dz);

        if (dist < 0.5f)
        {
            mCurrentPath.Pop();
            if (mCurrentPath.Count == 0)
                return;

            waypoint = mCurrentPath.Peek();
            dx = waypoint.X + 0.5f - mParentEntity.Position.X;
            dz = waypoint.Z + 0.5f - mParentEntity.Position.Z;
            dist = MathF.Sqrt(dx * dx + dz * dz);
        }

        if (dist < 0.01f)
            return;

        dx /= dist;
        dz /= dist;

        float velY = mParentEntity.Velocity.Y;
        int currentY = (int)MathF.Floor(mParentEntity.Position.Y);

        if (mParentEntity.IsOnGround)
        {
            if (IsInFluid(world) && mRandom.NextSingle() < FLUID_JUMP_CHANCE)
                velY = Physics.JUMP_VEL;
            else if (waypoint.Y > currentY || ShouldJump(world, dx, dz))
                velY = Physics.JUMP_VEL;
        }

        mParentEntity.SetWalkVelocity(dx * speed, velY, dz * speed);
    }

    private bool IsInFluid(World world)
    {
        int x = (int)MathF.Floor(mParentEntity.Position.X);
        int y = (int)MathF.Floor(mParentEntity.Position.Y);
        int z = (int)MathF.Floor(mParentEntity.Position.Z);
        var block = world.GetBlock(x, y, z);
        return block == BlockType.Water || block == BlockType.Lava;
    }
}
