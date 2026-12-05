using DCI.Core;
using DCI.Rendering;

namespace DCI.GameEntity;

/// <summary>The player's body seen from outside, drawn only in the F5 view.</summary>
public partial class Player
{
    private const float MAX_HEAD_TURN = 50f * MathF.PI / 180f;
    private const float BODY_TURN_RATE = 12f;
    private const float WALK_PHASE_PER_BLOCK = 6f;
    private const float LIMB_RAMP_PER_TICK = 0.3f;
    private const float LIMB_DECAY_PER_TICK = 0.75f;

    private float mBodyYaw;
    private float mWalkPhase;
    private float mLimbSwing;

    public float ArmSwing;

    /// <summary>Camera.Yaw and the mesh rig's CreateRotationY use opposite conventions; a negation converts (RemotePlayerEntity does the same).</summary>
    private static float ToMeshYaw(float cameraYawDegrees) => -float.DegreesToRadians(cameraYawDegrees);

    private static float WrapAngle(float a)
    {
        while (a > MathF.PI)
        {
            a -= MathF.Tau;
        }
        while (a < -MathF.PI)
        {
            a += MathF.Tau;
        }
        return a;
    }

    private void UpdateBodyAnimation(float deltaTime)
    {
        float headYaw = ToMeshYaw(Camera.Yaw);
        float speed = HorizontalSpeed;
        bool moving = speed > 0.1f && Vehicle == null;

        if (moving)
        {
            mWalkPhase += speed * WALK_PHASE_PER_BLOCK * deltaTime;
            mLimbSwing = MathF.Min(1f, mLimbSwing + LIMB_RAMP_PER_TICK * deltaTime * TickSystem.TPS);
        }
        else
        {
            mLimbSwing *= MathF.Pow(LIMB_DECAY_PER_TICK, deltaTime * TickSystem.TPS);
            if (mLimbSwing < 0.01f) mLimbSwing = 0f;
        }

        // Not being looked at: keep the body lined up so toggling F5 starts from a natural pose, not a stale one
        if (!Camera.IsThirdPerson)
            mBodyYaw = headYaw;

        float diff = WrapAngle(headYaw - mBodyYaw);
        if (moving)
        {
            mBodyYaw += diff * MathF.Min(1f, BODY_TURN_RATE * deltaTime);
        }
        else if (MathF.Abs(diff) > MAX_HEAD_TURN)
        {
            mBodyYaw += diff - MathF.Sign(diff) * MAX_HEAD_TURN;
        }
    }

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        // Feet placed EyeHeight below the camera, so the body follows step smoothing with the view
        var feet = new Vector3(Camera.Position.X, Camera.Position.Y - EyeHeight, Camera.Position.Z);

        var pose = new PlayerModel.Pose()
        {
            Position = feet,
            BodyYaw = mBodyYaw,
            HeadYaw = ToMeshYaw(Camera.Yaw),
            HeadPitch = float.DegreesToRadians(Camera.Pitch),
            WalkPhase = mWalkPhase,
            LimbSwing = mLimbSwing,
            ArmSwing = ArmSwing,
            IsSneaking = IsSneaking,
            IsRiding = Vehicle != null,
            HeldItem = GameContext.Current.Hotbar?.GetSelectedStack(),
            StuckArrows = StuckArrows,
            ArrowSeed = Id,
        };

        if (IsSleeping)
        {
            float bedYaw = MathF.Atan2(-mBedDir.Z, mBedDir.X);
            pose.Position = SleepingFeetPosition();
            pose.BodyYaw = pose.HeadYaw = bedYaw;
            pose.HeadPitch = pose.LimbSwing = pose.ArmSwing = 0f;
            pose.IsSleeping = true;
            pose.HeldItem = null;
        }
        pose.ArmorFrom(GameContext.Current.PlayerInventory);
        PlayerModel.Draw(pose, view, projection);
    }
}
