using DCI.Core;
using DCI.Terrain;

namespace DCI.GameEntity.AI;

/// <summary>Spider AI: only aggroes in dim light (may calm down in bright light), sometimes leaps, and wanders on its own while calm</summary>
public class SpiderAi : HostileEntityAi
{
    protected override bool RecoversWhenBlocked => false;

    private const int ATTACK_COOLDOWN = 20;
    private const int ATTACK_DAMAGE = 2;
    private const float DETECTION_RANGE = 32f;
    private const float BRIGHT_THRESHOLD = 0.5f;
    private const float DEAGGRO_CHANCE = 1f / 100f;
    private const float LEAP_CHANCE = 1f / 10f;
    private const float LEAP_MIN_DIST = 2f;
    private const float LEAP_MAX_DIST = 6f;
    private const float LEAP_HORIZONTAL = 5f;

    protected override float AttackRange => 2.5f;
    protected override float DetectionRange => DETECTION_RANGE;

    private int mAttackCooldown;
    private bool mIsAggroed;

    private float mWanderDirX;
    private float mWanderDirZ;
    private int mWanderTimer;

    public SpiderAi(Entity entity) : base(entity)
    {
    }

    private float GetBrightness(World world)
    {
        int x = (int)MathF.Floor(mParentEntity.Position.X);
        int y = (int)MathF.Floor(mParentEntity.Position.Y);
        int z = (int)MathF.Floor(mParentEntity.Position.Z);

        int skylightSub = MobSpawner.GetSkylightSubtracted();

        int skyLight = world.GetSkyLight(x, y, z);
        int blockLight = world.GetBlockLight(x, y, z);
        int effective = Math.Max(0, Math.Max(blockLight, skyLight - skylightSub));

        return effective / (float)Chunk.MAX_LIGHT;
    }

    public override void Tick(World world)
    {
        float brightness = GetBrightness(world);

        if (mWasHurt)
            mIsAggroed = true;

        // Small chance each tick to calm down in bright light, so it doesn't switch off at once
        if (mIsAggroed && brightness >= BRIGHT_THRESHOLD && mRandom.NextDouble() < DEAGGRO_CHANCE)
            mIsAggroed = false;

        if (!mIsAggroed && brightness < BRIGHT_THRESHOLD)
        {
            var seen = world.NearestPlayerTo(mParentEntity.Position);
            if (seen != null && (seen.Position - mParentEntity.Position).Length() <= DETECTION_RANGE)
                mIsAggroed = true;
        }

        if (mIsAggroed)
        {
            base.Tick(world);
        }
        else
        {
            mWasHurt = false;
            PassiveWander(world);
            FaceMovementDirection();
        }
    }

    protected override void OnAttackEntity(World world, float dist)
    {
        if (dist >= LEAP_MIN_DIST && dist <= LEAP_MAX_DIST && mRandom.NextDouble() < LEAP_CHANCE && mParentEntity.IsOnGround)
        {
            var leapTarget = world.NearestPlayerTo(mParentEntity.Position);
            if (leapTarget == null) return;

            Vector3 toPlayer = leapTarget.Position - mParentEntity.Position;
            Vector3 dir = new Vector3(toPlayer.X, 0f, toPlayer.Z);
            if (dir.LengthSquared() > 0.01f)
                dir = Vector3.Normalize(dir);

            mParentEntity.Velocity = new Vector3(dir.X * LEAP_HORIZONTAL, Physics.JUMP_VEL, dir.Z * LEAP_HORIZONTAL);
            return;
        }

        if (mAttackCooldown > 0)
        {
            mAttackCooldown--;
            return;
        }

        var player = world.NearestPlayerTo(mParentEntity.Position);
        if (player == null) return;

        int damage = DifficultyRules.ScaleMobDamage(ATTACK_DAMAGE, GameContext.Current.Difficulty);
        if (damage > 0)
        {
            player.AttackFrom(mParentEntity.Position, damage, mParentEntity);
        }

        mAttackCooldown = ATTACK_COOLDOWN;
    }

    private void PassiveWander(World world)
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
}