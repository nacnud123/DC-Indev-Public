using DCI.Core;
using DCI.Terrain;

namespace DCI.GameEntity.AI;

/// <summary>Sits still, then hops, at the nearest player within range or somewhere random</summary>
public class SlimeAi : EntityAi
{
    private const float DETECTION_RANGE = 16f;
    private const float HOP_UP = Physics.JUMP_VEL;
    private const float HOP_SPEED_BASE = 2.5f, HOP_SPEED_PER_SIZE = 0.5f;

    private readonly Slime mSlime;
    private int mHopDelay;

    public SlimeAi(Slime slime) : base(slime)
    {
        mSlime = slime;
        mHopDelay = GameContext.Current.GameRandom.Next(10, 40);
    }

    public override void Tick(World world)
    {
        // In the air the hop's momentum carries it; only a landed slime decides anything
        if (!mParentEntity.IsOnGround)
            return;

        mParentEntity.SetWalkVelocity(0f, mParentEntity.Velocity.Y, 0f);
        if (--mHopDelay > 0)
            return;

        var rng = GameContext.Current.GameRandom;
        var target = world.NearestPlayerTo(mParentEntity.Position);
        var toTarget = target != null ? target.Position - mParentEntity.Position : Vector3.Zero;
        toTarget.Y = 0f;
        bool chasing = target is { IsAlive: true } && toTarget.Length() is > 0.01f and < DETECTION_RANGE;

        // 10 to 30 ticks between hops, a third of that while chasing
        mHopDelay = rng.Next(20) + 10;
        if (chasing)
            mHopDelay /= 3;

        Vector3 dir;
        if (chasing)
            dir = Vector3.Normalize(toTarget);
        else
        {
            float angle = rng.NextSingle() * MathF.Tau;
            dir = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle));
        }

        float speed = HOP_SPEED_BASE + HOP_SPEED_PER_SIZE * mSlime.Size;
        mParentEntity.Velocity = new Vector3(dir.X * speed, HOP_UP, dir.Z * speed);
        mParentEntity.Yaw = MathF.Atan2(dir.X, dir.Z) - MathF.PI / 2f;
        mSlime.PlayHopSound();
    }
}
