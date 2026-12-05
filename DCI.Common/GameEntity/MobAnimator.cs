using DCI.Core;
using DCI.Terrain;

namespace DCI.GameEntity;

/// <summary>A mob's walk cycle and head turning, ticked from its Tick and TickProxyAnimation.</summary>
public sealed class MobAnimator
{
    private const float SWING_DECAY = 0.75f;
    private const float HEAD_LOOK_RANGE = 8f;
    private const float HEAD_TURN_SPEED = 0.15f;
    private const float MAX_HEAD_YAW = MathF.PI / 2f;
    private const float MAX_HEAD_PITCH = MathF.PI / 6f;
    private const float PLAYER_EYE = 0.9f;
    private const int ATTACK_SWING_TICKS = 8;

    private readonly float mMaxSwing;
    private readonly float mWalkSpeed;

    public float WalkPhase { get; private set; }
    public float LimbSwing { get; private set; }
    public float HeadYaw { get; private set; }
    public float HeadPitch { get; private set; }
    public int AgeTicks { get; private set; }
    private int mAttackTicks;

    public float Age(float partialTick) => AgeTicks + partialTick;

    public void StartAttackSwing() => mAttackTicks = 1;

    public float AttackLift(float partialTick)
    {
        if (mAttackTicks == 0)
            return 0f;

        float progress = MathF.Min((mAttackTicks - 1 + partialTick) / ATTACK_SWING_TICKS, 1f);
        return MathF.Sin(progress * MathF.PI);
    }

    public MobAnimator(float maxSwing, float walkSpeed)
    {
        mMaxSwing = maxSwing;
        mWalkSpeed = walkSpeed;
    }

    public float Swing(float phaseOffset = 0f) => MathF.Sin(WalkPhase + phaseOffset) * mMaxSwing * LimbSwing;

    public void TickWalk(Vector3 velocity)
    {
        AgeTicks++;
        if (mAttackTicks > 0 && ++mAttackTicks > ATTACK_SWING_TICKS)
            mAttackTicks = 0;

        float hSpeed = MathF.Sqrt(velocity.X * velocity.X + velocity.Z * velocity.Z);
        if (hSpeed > 0.01f)
        {
            WalkPhase += hSpeed * mWalkSpeed * TickSystem.TICK_DURATION;
            LimbSwing = 1f;
            return;
        }

        LimbSwing *= SWING_DECAY;
        if (LimbSwing < 0.01f)
            LimbSwing = 0f;
    }

    public void TickHeadLook(Entity mob, float headHeight)
    {
        var v = mob.Velocity;
        bool still = v.X * v.X + v.Z * v.Z < 0.0001f;
        var lookAt = still ? mob.World?.NearestPlayerTo(mob.Position) : null;
        if (still && lookAt == null)
            return;

        Vector3 toPlayer = lookAt != null ? lookAt.Position - mob.Position : Vector3.Zero;
        float distSq = toPlayer.LengthSquared();
        if (lookAt == null || distSq >= HEAD_LOOK_RANGE * HEAD_LOOK_RANGE || distSq <= 0.01f)
        {
            HeadYaw *= 1f - HEAD_TURN_SPEED;
            HeadPitch *= 1f - HEAD_TURN_SPEED;
            return;
        }

        // Atan2(X, Z) is 90 degrees off the model's forward axis; wrapped so it turns the short way
        float yaw = MathF.Atan2(toPlayer.X, toPlayer.Z) - MathF.PI / 2f - mob.Yaw;
        yaw = MathF.IEEERemainder(yaw, MathF.Tau);
        yaw = Math.Clamp(yaw, -MAX_HEAD_YAW, MAX_HEAD_YAW);

        float dy = lookAt.Position.Y + PLAYER_EYE - (mob.Position.Y + headHeight);
        float dxz = MathF.Sqrt(toPlayer.X * toPlayer.X + toPlayer.Z * toPlayer.Z);
        float pitch = Math.Clamp(MathF.Atan2(dy, dxz), -MAX_HEAD_PITCH, MAX_HEAD_PITCH);

        HeadYaw += (yaw - HeadYaw) * HEAD_TURN_SPEED;
        HeadPitch += (pitch - HeadPitch) * HEAD_TURN_SPEED;
    }
}
