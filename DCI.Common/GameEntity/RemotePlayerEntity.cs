using DCI.Items;
using DCI.Rendering;
using DCI.Terrain;

namespace DCI.GameEntity;

/// <summary>Interpolation and animation state for a remote player, drawn by PlayerModel; the server owns its position.</summary>
public sealed class RemotePlayerEntity : Entity
{
    private const float WALK_ANIM_SPEED = 6f;
    private const float SWING_DECAY = 0.75f;
    private const float SWING_RAMP = 0.3f;

    private const float LERP_RATE = 0.6f;

    private const float ARM_SWING_STEP = 1f / 6f;

    private Vector3 mPrevServerPos, mLatestServerPos;
    private float mPrevYaw, mLatestYaw, mLatestPitch;
    private float mAlpha;

    private float mWalkPhase, mLimbSwing, mArmSwing;

    public string Name = "";
    public bool IsSneaking;

    public bool IsRiding;

    public ItemStack? HeldItem;

    public readonly ArmorTier?[] Armor = new ArmorTier?[4];

    public bool HasPumpkinHead;

    /// <summary>Targetable but never damaged locally; attacks become UseEntity packets and the server decides</summary>
    public override bool IsTargetable => true;
    public override float Width { get; set; } = 0.6f;
    public override float Height { get; set; } = 1.8f;
    public override float Scale => PlayerModel.MODEL_SCALE;

    public RemotePlayerEntity(int entityId, string name, Vector3 position, float yawDegrees, float pitchDegrees)
    {
        AssignNetworkId(entityId);
        Name = name;

        Position = position;
        Yaw = ToMeshYaw(yawDegrees);

        mPrevServerPos = mLatestServerPos = position;
        mPrevYaw = mLatestYaw = Yaw;
        mLatestPitch = float.DegreesToRadians(pitchDegrees);
        mAlpha = 1f;

        InitShader();
        PlayerModel.EnsureLoaded();
    }

    public Vector3 ServerPosition => mLatestServerPos;

    public float ServerYaw => mLatestYaw;
    public float ServerPitch => mLatestPitch;

    public void OnServerPosition(Vector3 position, float yawDegrees, float pitchDegrees)
    {
        mPrevServerPos = Position;
        mPrevYaw = Yaw;
        mLatestServerPos = position;
        mLatestYaw = ToMeshYaw(yawDegrees);
        mLatestPitch = float.DegreesToRadians(pitchDegrees);
        mAlpha = 0f;
    }

    public void OnServerLook(float yawDegrees, float pitchDegrees)
    {
        mPrevYaw = Yaw;
        mLatestYaw = ToMeshYaw(yawDegrees);
        mLatestPitch = float.DegreesToRadians(pitchDegrees);
        mAlpha = 0f;
    }

    private static float ToMeshYaw(float cameraYawDegrees) => -float.DegreesToRadians(cameraYawDegrees);

    public void OnSwingArm() => mArmSwing = ARM_SWING_STEP;

    /// <summary>No base.Tick: that runs gravity and collision, which the server already did.</summary>
    public override void Tick(World world)
    {
        mAlpha = MathF.Min(1f, mAlpha + LERP_RATE);

        var previous = Position;
        Position = Vector3.Lerp(mPrevServerPos, mLatestServerPos, mAlpha);
        Yaw = LerpAngle(mPrevYaw, mLatestYaw, mAlpha);

        // Walk cycle is inferred from actual movement, since the server never says "this player is walking"
        float horizontalSpeed = new Vector2(Position.X - previous.X, Position.Z - previous.Z).Length();
        if (horizontalSpeed > 0.001f)
        {
            mWalkPhase += horizontalSpeed * WALK_ANIM_SPEED;
            mLimbSwing = MathF.Min(1f, mLimbSwing + SWING_RAMP);
        }
        else
        {
            mLimbSwing *= SWING_DECAY;
            if (mLimbSwing < 0.01f) mLimbSwing = 0f;
        }

        if (mArmSwing > 0f)
        {
            mArmSwing += ARM_SWING_STEP;
            if (mArmSwing >= 1f) mArmSwing = 0f;
        }
    }

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        PlayerModel.Draw(new PlayerModel.Pose()
        {
            Position = Position,
            BodyYaw = Yaw,
            HeadYaw = mLatestYaw,
            HeadPitch = mLatestPitch,
            WalkPhase = mWalkPhase,
            LimbSwing = mLimbSwing,
            ArmSwing = mArmSwing,
            IsSneaking = IsSneaking,
            IsRiding = IsRiding,
            HeldItem = HeldItem,
            Helmet = Armor[(int)ArmorSlot.Head],
            Chestplate = Armor[(int)ArmorSlot.Chest],
            Leggings = Armor[(int)ArmorSlot.Legs],
            Boots = Armor[(int)ArmorSlot.Feet],
            HasPumpkinHead = HasPumpkinHead,
            StuckArrows = StuckArrows,
            ArrowSeed = Id,
        }, view, projection);
    }

    private static float LerpAngle(float a, float b, float t)
    {
        float delta = ((b - a + 3f * MathF.PI) % (2f * MathF.PI)) - MathF.PI;
        return a + delta * t;
    }
}
