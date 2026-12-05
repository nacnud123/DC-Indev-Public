using DCI.Core;
using DCI.Rendering;
using DCI.GameEntity.AI;
using DCI.Items;
using DCI.Terrain;

namespace DCI.GameEntity;

/// <summary>Chicken: body, head, two legs and two wings that flap while airborne, animated part by part</summary>
public class Chicken : Entity
{
    public override SpawnGroup SpawnGroup => SpawnGroup.Passive;
    public override bool CanDespawn => true;
    protected override string? SoundFolder => "Chicken";

    public override bool IsPhysicallySolid => true;

    private const float TERMINAL_FALL_VELOCITY = -.15f;
    private int mEggTimer;

    private const string BODY_MODEL = "Resources/Entities/Chicken/ChickenBody/ChickenBody.obj";
    private const string BODY_TEXTURE = "Resources/Entities/Chicken/ChickenBody/texture.png";
    private const string HEAD_MODEL = "Resources/Entities/Chicken/ChickenHead/ChickenHead.obj";
    private const string HEAD_TEXTURE = "Resources/Entities/Chicken/ChickenHead/Head.png";
    private const string LEG_MODEL = "Resources/Entities/Chicken/ChickenLeg/ChickenLeg.obj";
    private const string LEG_TEXTURE = "Resources/Entities/Chicken/ChickenLeg/Leg.png";
    private const string WING_MODEL = "Resources/Entities/Chicken/ChickenArm/ChickenArm.obj";
    private const string WING_TEXTURE = "Resources/Entities/Chicken/ChickenArm/texture.png";

    private static readonly Vector3 BodyOffset = Vector3.Zero;
    private static readonly Vector3 HeadOffset = Vector3.Zero;
    private static readonly Vector3 RightLegOffset = Vector3.Zero;
    private static readonly Vector3 LeftLegOffset = new(0f, 0f, -0.14f);
    private static readonly Vector3 LegPivot = new(0f, 0.25f, 0.07f);
    private static readonly Vector3 HeadPivot = new(0.12f, 0.5f, 0f);
    private static readonly Vector3 RightWingOffset = new(0f, 0f, -0.16875f);
    private static readonly Vector3 LeftWingOffset = new(0f, 0f, 0.16875f);
    private static readonly Vector3 WingPivot = new(0f, 0.5f, 0f);

    private const float FLAP_RISE = 1.2f, FLAP_FALL = 0.3f, FLAP_PHASE_STEP = 2f;
    private const float FLAP_SPEED_DECAY = 0.9f;
    private const float PROXY_AIRBORNE_SPEED = 0.5f;
    private float mFlapPhase, mPrevFlapPhase;
    private float mFlapAmount, mPrevFlapAmount;
    private float mFlapSpeed;

    private const float MAX_LEG_SWING = MathF.PI / 5f;
    private const float WALK_ANIM_SPEED = 8f;
    private readonly MobAnimator mAnim = new(MAX_LEG_SWING, WALK_ANIM_SPEED);

    private readonly IRenderHandle? mBodyModel;
    private readonly IRenderHandle? mHeadModel;
    private readonly IRenderHandle? mLegModel;
    private readonly IRenderHandle? mWingModel;


    public override float Width => 0.5f;
    public override float Height => 0.7f;
    public override float WalkSpeed => 1.5f;
    public override int Health { get; set; } = 4;

    public Chicken(Vector3 position)
    {
        Position = position;
        InitShader();
        mBodyModel = RenderBackend.Current.LoadModel(BODY_MODEL, BODY_TEXTURE);
        mHeadModel = RenderBackend.Current.LoadModel(HEAD_MODEL, HEAD_TEXTURE);
        mLegModel = RenderBackend.Current.LoadModel(LEG_MODEL, LEG_TEXTURE);
        mWingModel = RenderBackend.Current.LoadModel(WING_MODEL, WING_TEXTURE);
        CurrentAI = new PassiveEntityAi(this);
        mEggTimer = GameContext.Current.GameRandom.Next(TickSystem.TPS * 300, TickSystem.TPS * 600);
    }

    public override void Tick(World world)
    {
        base.Tick(world);
        CurrentAI.Tick(world);
        UpdateAnimation();

        if (Velocity.Y < TERMINAL_FALL_VELOCITY)
            Velocity = Velocity with { Y = TERMINAL_FALL_VELOCITY };

        if (--mEggTimer <= 0)
        {
            world.AddEntity(new DroppedItemEntity(Position, ItemStack.FromItem(ItemType.Egg)));
            mEggTimer = GameContext.Current.GameRandom.Next(TickSystem.TPS * 300, TickSystem.TPS * 600);
        }
    }

    protected override void TickProxyAnimation() => UpdateAnimation();

    private void UpdateAnimation()
    {
        mAnim.TickWalk(Velocity);
        mAnim.TickHeadLook(this, HeadOffset.Y * Scale);
        TickFlap();
    }

    private void TickFlap()
    {
        bool airborne = IsRemoteProxy ? MathF.Abs(Velocity.Y) > PROXY_AIRBORNE_SPEED : !IsOnGround;

        mPrevFlapPhase = mFlapPhase;
        mPrevFlapAmount = mFlapAmount;
        mFlapAmount = Math.Clamp(mFlapAmount + (airborne ? FLAP_RISE : -FLAP_FALL), 0f, 1f);

        if (airborne)
            mFlapSpeed = 1f;
        mFlapSpeed *= FLAP_SPEED_DECAY;
        mFlapPhase += mFlapSpeed * FLAP_PHASE_STEP;
    }

    private float WingLift()
    {
        float phase = mPrevFlapPhase + (mFlapPhase - mPrevFlapPhase) * PartialTick;
        float amount = mPrevFlapAmount + (mFlapAmount - mPrevFlapAmount) * PartialTick;
        return (MathF.Sin(phase) + 1f) * amount;
    }

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        Matrix4x4 entityBase = Matrix4x4.CreateScale(Scale) * DeathRoll() * Matrix4x4.CreateRotationY(Yaw) * Matrix4x4.CreateTranslation(Position);
        Matrix4x4 vp = view * projection;

        DrawPart(mBodyModel, Matrix4x4.CreateTranslation(BodyOffset) * entityBase * vp);

        Matrix4x4 headLocal = Jointed(Matrix4x4.CreateRotationZ(mAnim.HeadPitch) * Matrix4x4.CreateRotationY(mAnim.HeadYaw), HeadPivot, HeadOffset);
        DrawPart(mHeadModel, headLocal * entityBase * vp);

        float swing1 = mAnim.Swing();
        float swing2 = mAnim.Swing(MathF.PI);
        DrawLeg(swing1, LeftLegOffset, entityBase, vp);
        DrawLeg(swing2, RightLegOffset, entityBase, vp);

        // Rotating about +X swings the hanging edge toward -Z, so the -Z wing lifts with a positive angle
        float lift = WingLift();
        DrawWing(lift, RightWingOffset, entityBase, vp);
        DrawWing(-lift, LeftWingOffset, entityBase, vp);
    }

    private void DrawWing(float angle, Vector3 offset, Matrix4x4 entityBase, Matrix4x4 vp)
    {
        Matrix4x4 wingLocal = Jointed(Matrix4x4.CreateRotationX(angle), WingPivot, offset);
        DrawPart(mWingModel, wingLocal * entityBase * vp);
    }

    private void DrawLeg(float swingAngle, Vector3 offset, Matrix4x4 entityBase, Matrix4x4 vp)
    {
        Matrix4x4 legLocal = Jointed(Matrix4x4.CreateRotationZ(swingAngle), LegPivot, offset);
        DrawPart(mLegModel, legLocal * entityBase * vp);
    }

    public override void TakeDamage(int amount)
    {
        base.TakeDamage(amount);
        if (!IsAlive)
        {
            DropFew(ItemType.Feather);
        }
    }
}
