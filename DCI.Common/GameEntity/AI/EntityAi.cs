using DCI.GameEntity.AI.Pathfinding;
using DCI.Terrain;

namespace DCI.GameEntity.AI;

/// <summary>Base for mob AI: an A* pathfinder plus helpers for repathing, arrival, ground finding, jumping, facing and getting unstuck</summary>
public abstract class EntityAi
{
    protected readonly Entity mParentEntity;
    protected readonly Random mRandom = new();
    private readonly AStarPathfinder mPathfinder = new();

    protected Stack<Vector3i>? mCurrentPath;
    protected Vector3i? mCurrentTarget;
    protected int mStateTimer;
    protected int mPathRecalculateTimer;

    protected bool mWasHurt;

    public virtual bool IsFleeing => false;

    protected EntityAi(Entity entity)
    {
        mParentEntity = entity;
    }

    public abstract void Tick(World world);

    /// <summary>Recomputes mCurrentPath to mCurrentTarget via A*; expensive, so callers should gate calls behind a cooldown timer</summary>
    protected void RecalculatePath(World world)
    {
        if (!mCurrentTarget.HasValue)
            return;

        Vector3i startPos = new(
            (int)MathF.Floor(mParentEntity.Position.X),
            (int)MathF.Floor(mParentEntity.Position.Y),
            (int)MathF.Floor(mParentEntity.Position.Z)
        );

        mCurrentPath = mPathfinder.FindPath(world, startPos, mCurrentTarget.Value);
    }

    protected bool ReachedTarget()
    {
        if (!mCurrentTarget.HasValue)
            return true;

        float distX = MathF.Abs(mParentEntity.Position.X - (mCurrentTarget.Value.X + 0.5f));
        float distZ = MathF.Abs(mParentEntity.Position.Z - (mCurrentTarget.Value.Z + 0.5f));

        return distX < 0.25f && distZ < 0.25f;
    }

    protected int FindGroundLevel(World world, float x, float z)
    {
        int startY = (int)MathF.Floor(mParentEntity.Position.Y);
        int xI = (int)MathF.Floor(x);
        int zI = (int)MathF.Floor(z);

        for (int y = startY; y > 0; y--)
        {
            if (world.GetBlock(xI, y - 1, zI) != BlockType.Air && world.GetBlock(xI, y, zI) == BlockType.Air && world.GetBlock(xI, y + 1, zI) == BlockType.Air)
            {
                return y;
            }
        }

        for (int y = startY + 1; y < startY + 5; y++)
        {
            if (world.GetBlock(xI, y - 1, zI) != BlockType.Air && world.GetBlock(xI, y, zI) == BlockType.Air && world.GetBlock(xI, y + 1, zI) == BlockType.Air)
            {
                return y;
            }
        }

        return -1;
    }

    protected bool ShouldJump(World world, float dirX, float dirZ)
    {
        int checkX = (int)MathF.Floor(mParentEntity.Position.X + dirX * 1.0f);
        int checkY = (int)MathF.Floor(mParentEntity.Position.Y);
        int checkZ = (int)MathF.Floor(mParentEntity.Position.Z + dirZ * 1.0f);

        bool blockAtFeet = Physics.CollisionHeight(world, checkX, checkY, checkZ) != null;
        bool blockAtHead = Physics.CollisionHeight(world, checkX, checkY + 1, checkZ) != null;

        return blockAtFeet && !blockAtHead;
    }

    protected void FaceMovementDirection()
    {
        if (MathF.Abs(mParentEntity.Velocity.X) > 0.01f || MathF.Abs(mParentEntity.Velocity.Z) > 0.01f)
            mParentEntity.Yaw = MathF.Atan2(mParentEntity.Velocity.X, mParentEntity.Velocity.Z) - MathF.PI / 2;
    }

    private int mBlockedTicks;

    protected virtual bool RecoversWhenBlocked => true;

    internal void TrackProgress(Vector3 wanted, Vector3 moved)
    {
        float wantedSq = wanted.X * wanted.X + wanted.Z * wanted.Z;
        float movedSq = moved.X * moved.X + moved.Z * moved.Z;
        if (!RecoversWhenBlocked || wantedSq < 1e-4f || movedSq > wantedSq * 0.25f)
        {
            mBlockedTicks = 0;
            return;
        }

        mBlockedTicks++;
        if (mBlockedTicks % 10 == 0 && mParentEntity.IsOnGround)
            mParentEntity.Velocity = mParentEntity.Velocity with { Y = Physics.JUMP_VEL };

        if (mBlockedTicks >= 40)
        {
            mBlockedTicks = 0;
            mCurrentPath = null;
            mPathRecalculateTimer = 0;
            OnStuck();
        }
    }

    protected virtual void OnStuck() { }

    public void OnHurt()
    {
        mWasHurt = true;
    }
}
