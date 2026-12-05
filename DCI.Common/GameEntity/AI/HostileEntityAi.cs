using DCI.Core;
using DCI.Terrain;

namespace DCI.GameEntity.AI;

/// <summary>Hostile AI: Idle, Chasing and Wandering (losing sight falls back to wandering); subclasses set ranges and attacks</summary>
public class HostileEntityAi : EntityAi
{
    private enum State
    {
        Idle,
        Chasing,
        Wandering
    }

    private const int PATH_RECALC_TICKS = 20;
    private const int WANDER_RADIUS = 10;

    private const int STUCK_CHECK_TICKS = 20;
    private const float STUCK_DIST_SQ = 0.1f * 0.1f;
    private int mStuckCheckTimer = STUCK_CHECK_TICKS;
    private Vector3 mStuckCheckPos;

    protected virtual float DetectionRange => 32f;

    protected virtual float AttackRange => 2.5f;

    private State mCurrentState = State.Idle;
    private bool mSuppressMovement;

    private float mWanderDirX;
    private float mWanderDirZ;
    private int mWanderTimer;

    public HostileEntityAi(Entity entity) : base(entity)
    {
    }

    public override void Tick(World world)
    {
        // Getting hurt always starts a chase, even without line of sight
        if (mWasHurt)
        {
            mWasHurt = false;
            mCurrentState = State.Chasing;
            mCurrentPath = null;
        }

        mSuppressMovement = false;

        var target = world.NearestPlayerTo(mParentEntity.Position);
        if (target == null)
            return;

        Vector3 playerPos = target.Position;
        float dist = (playerPos - mParentEntity.Position).Length();

        bool inRange = dist <= DetectionRange;
        // Only raycast for line of sight when in range
        bool hasLos = inRange && HasLineOfSight(world, playerPos);

        if (hasLos)
        {
            mCurrentState = State.Chasing;
        }
        else if (mCurrentState == State.Chasing)
        {
            mCurrentState = State.Wandering;
            mCurrentPath = null;
        }

        switch (mCurrentState)
        {
            case State.Chasing:
                FacePlayer(playerPos);
                if (hasLos && dist <= AttackRange)
                {
                    mParentEntity.SetWalkVelocity(0f, mParentEntity.Velocity.Y, 0f);
                    OnAttackEntity(world, dist);
                    mSuppressMovement = true;
                }
                else
                {
                    ChasePlayer(world, playerPos);
                }

                break;

            case State.Wandering:
                Wander(world);
                break;

            case State.Idle:
                mParentEntity.SetWalkVelocity(0f, mParentEntity.Velocity.Y, 0f);

                if (hasLos)
                    mCurrentState = State.Chasing;
                break;
        }

        if (!mSuppressMovement)
        {
            FaceMovementDirection();
        }
    }

    protected virtual void OnAttackEntity(World world, float dist)
    {
    }

    private void FacePlayer(Vector3 playerPos)
    {
        float dx = playerPos.X - mParentEntity.Position.X;
        float dz = playerPos.Z - mParentEntity.Position.Z;
        float hLen = MathF.Sqrt(dx * dx + dz * dz);
        if (hLen > 0.01f)
            mParentEntity.Yaw = MathF.Atan2(dx, dz) - MathF.PI / 2f;
    }

    private void ChasePlayer(World world, Vector3 playerPos)
    {
        mCurrentTarget = new Vector3i(
            (int)MathF.Floor(playerPos.X),
            (int)MathF.Floor(playerPos.Y),
            (int)MathF.Floor(playerPos.Z));

        mPathRecalculateTimer--;
        if (mPathRecalculateTimer <= 0 || mCurrentPath == null || mCurrentPath.Count == 0)
        {
            mPathRecalculateTimer = PATH_RECALC_TICKS;
            RecalculatePath(world);
        }
        else if (--mStuckCheckTimer <= 0)
        {
            mStuckCheckTimer = STUCK_CHECK_TICKS;
            if (Vector3.DistanceSquared(mParentEntity.Position, mStuckCheckPos) < STUCK_DIST_SQ)
            {
                mPathRecalculateTimer = 0;
                RecalculatePath(world);
            }
            mStuckCheckPos = mParentEntity.Position;
        }

        MoveAlongPath(world);
    }

    private void MoveAlongPath(World world)
    {
        if (mCurrentPath == null || mCurrentPath.Count == 0)
        {
            mParentEntity.SetWalkVelocity(0f, mParentEntity.Velocity.Y, 0f);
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
        if (mParentEntity.IsOnGround && (waypoint.Y > currentY || ShouldJump(world, dx, dz)))
            velY = Physics.JUMP_VEL;

        mParentEntity.SetWalkVelocity(dx * mParentEntity.WalkSpeed, velY, dz * mParentEntity.WalkSpeed);
    }

    protected override void OnStuck() => mWanderTimer = 0;

    private void Wander(World world)
    {
        mWanderTimer--;
        if (mWanderTimer <= 0)
        {
            mWanderTimer = 60 + mRandom.Next(60);
            if (mRandom.NextDouble() < 0.4)
            {
                mWanderDirX = 0f;
                mWanderDirZ = 0f;
            }
            else
            {
                float angle = (float)(mRandom.NextDouble() * MathF.PI * 2f);
                mWanderDirX = MathF.Cos(angle);
                mWanderDirZ = MathF.Sin(angle);
            }
        }

        if (mWanderDirX == 0f && mWanderDirZ == 0f)
        {
            mParentEntity.SetWalkVelocity(0f, mParentEntity.Velocity.Y, 0f);
            return;
        }

        float velY = mParentEntity.Velocity.Y;
        if (mParentEntity.IsOnGround && ShouldJump(world, mWanderDirX, mWanderDirZ))
            velY = Physics.JUMP_VEL;

        mParentEntity.SetWalkVelocity(
            mWanderDirX * mParentEntity.WalkSpeed * 0.5f,
            velY,
            mWanderDirZ * mParentEntity.WalkSpeed * 0.5f);
    }

    private bool HasLineOfSight(World world, Vector3 playerPos)
    {
        Vector3 eye = mParentEntity.Position + new Vector3(0f, mParentEntity.Height * 0.9f, 0f);
        Vector3 delta = playerPos + new Vector3(0f, 0.9f, 0f) - eye;
        float dist = delta.Length();
        if (dist < 0.01f) return true;
        var hit = world.RaycastBlocksOnly(eye, delta / dist, dist, solidOnly: true);
        return hit.Type != RaycastHitType.Block;
    }
}