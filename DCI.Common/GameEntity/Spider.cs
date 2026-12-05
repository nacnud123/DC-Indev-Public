using DCI.Rendering;
using DCI.Core;
using DCI.GameEntity.AI;
using DCI.Items;
using DCI.Terrain;

namespace DCI.GameEntity;

/// <summary>Hostile at night, passive by day (see SpiderAi); drawn from separate body, head and leg parts</summary>
public class Spider : Entity
{
    protected override string? SoundFolder => "Spider";
    protected override bool TakesFallDamage => true;
    protected override string HurtKind => "Hit";
    public override bool IsMonster => true;
    public override SpawnGroup SpawnGroup => SpawnGroup.Hostile;
    public override bool CanDespawn => true;
    public override bool IsPhysicallySolid => true;

    private const string BODY_MODEL = "Resources/Entities/Spider/SpiderBody/SpiderBody.obj";
    private const string BODY_TEXTURE = "Resources/Entities/Spider/SpiderBody/SpiderBody.png";
    private const string HEAD_MODEL = "Resources/Entities/Spider/SpiderHead/SpiderHead.obj";
    private const string HEAD_TEXTURE = "Resources/Entities/Spider/SpiderHead/SpiderHead.png";
    private const string LEG_MODEL = "Resources/Entities/Spider/SpiderLegs/SpiderLegs.obj";
    private const string LEG_TEXTURE = "Resources/Entities/Spider/SpiderLegs/Legs.png";

    private static readonly Vector3 BodyOffset = new(0f, 0.1f, 0f);
    private static readonly Vector3 BodyRotation = new(0f, -90f, 0f);
    private static readonly Vector3 HeadOffset = new(0.15f, 0.1f, 0f);
    private static readonly Vector3 HeadRotation = new(0f, -90f, 0f);
    private static readonly float[] HipX = { 0.105f, 0.04f, -0.03f, -0.10f };
    private static readonly float[] HipZ = { 0.025f, 0.055f, 0.055f, 0.055f };
    private const float HIP_Y = 0.1625f;

    private static readonly float[] LegFan = { 45f, 22.5f, -22.5f, -45f };
    private static readonly float[] LegDroop = { 55f, 45f, 45f, 55f };

    private const float MAX_LEG_SWING = MathF.PI / 8f;
    private const float LEG_LIFT = 1f;
    private const float WALK_ANIM_SPEED = 8f;
    private readonly MobAnimator mAnim = new(MAX_LEG_SWING, WALK_ANIM_SPEED);

    private readonly IRenderHandle? mBodyModel;
    private readonly IRenderHandle? mHeadModel;
    private readonly IRenderHandle? mLegModel;

    public override float Width => 1.4f;

    public override float Height => 0.9f;

    public override float Scale => 4f;

    public override float WalkSpeed => 3f;

    public override int Health { get; set; } = 16;

    public Spider(Vector3 position)
    {
        Position = position;
        InitShader();
        mBodyModel = RenderBackend.Current.LoadModel(BODY_MODEL, BODY_TEXTURE);
        mHeadModel = RenderBackend.Current.LoadModel(HEAD_MODEL, HEAD_TEXTURE);
        mLegModel = RenderBackend.Current.LoadModel(LEG_MODEL, LEG_TEXTURE);
        CurrentAI = new SpiderAi(this);
    }

    public override void Tick(World world)
    {
        base.Tick(world);

        if (HasCollidedHorizontally)
        {
            Velocity = Velocity with { Y = .2f * TickSystem.TPS };
            mFallDistance = 0f;
        }
        
        CurrentAI!.Tick(world);
        UpdateAnimation();
    }

    protected override void TickProxyAnimation() => UpdateAnimation();

    private void UpdateAnimation()
    {
        mAnim.TickWalk(Velocity);
    }

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        Matrix4x4 entityBase = Matrix4x4.CreateScale(Scale) * DeathRoll() * Matrix4x4.CreateRotationY(Yaw) *
                             Matrix4x4.CreateTranslation(Position);
        Matrix4x4 vp = view * projection;

        DrawPart(mBodyModel, RotationMatrix(BodyRotation) * Matrix4x4.CreateTranslation(BodyOffset) * entityBase * vp);
        DrawPart(mHeadModel, RotationMatrix(HeadRotation) * Matrix4x4.CreateTranslation(HeadOffset) * entityBase * vp);

        for (int pair = 0; pair < HipX.Length; pair++)
        {
            DrawLeg(pair, 1f, entityBase, vp);
            DrawLeg(pair, -1f, entityBase, vp);
        }
    }

    private void DrawLeg(int pair, float side, Matrix4x4 entityBase, Matrix4x4 vp)
    {
        // Neighbouring legs and opposite sides step in turn, so four are always down
        float phase = (pair + (side > 0f ? 0 : 1)) % 2 * MathF.PI;
        float swing = mAnim.Swing(phase);
        float lift = MathF.Max(0f, mAnim.Swing(phase + MathF.PI / 2f)) * LEG_LIFT;

        float droop = float.DegreesToRadians(LegDroop[pair]) - lift;
        float fan = float.DegreesToRadians(LegFan[pair]) + swing;

        // Tip the upright mesh out sideways and down, then fan it forward or back
        var rotation = Matrix4x4.CreateRotationX(side * (MathF.PI / 2f + droop))
                       * Matrix4x4.CreateRotationY(side * fan);
        var hip = new Vector3(HipX[pair], HIP_Y, side * HipZ[pair]);
        DrawPart(mLegModel, Jointed(rotation, Vector3.Zero, hip) * entityBase * vp);
    }

    private Matrix4x4 RotationMatrix(Vector3 deg) =>
        Matrix4x4.CreateRotationX(float.DegreesToRadians(deg.X))
        * Matrix4x4.CreateRotationY(float.DegreesToRadians(deg.Y))
        * Matrix4x4.CreateRotationZ(float.DegreesToRadians(deg.Z));

    public override void Dispose()
    {
    }

    public override void TakeDamage(int amount)
    {
        base.TakeDamage(amount);
        if (!IsAlive)
        {
            DropFew(ItemType.String);
        }
    }
}