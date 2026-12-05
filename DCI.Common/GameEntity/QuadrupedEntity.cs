using DCI.GameEntity.AI;
using DCI.Rendering;
using DCI.Terrain;

namespace DCI.GameEntity;

public readonly record struct ModelAsset(string Model, string Texture);

public sealed record QuadrupedRig(
    ModelAsset Body,
    ModelAsset Head,
    ModelAsset Leg,
    Vector3 BodyOffset,
    Vector3 HeadOffset,
    Vector3 LegPivot,
    Vector3? HeadPivot = null);

public abstract class QuadrupedEntity : Entity
{
    private const float MAX_LEG_SWING = MathF.PI / 4f;
    private const float WALK_ANIM_SPEED = 6f;

    private static readonly Vector3 FrontRightLegOffset = new(0.0625f, 0, -0.0625f);
    private static readonly Vector3 FrontLeftLegOffset = new(0.0625f, 0, 0.0625f);
    private static readonly Vector3 BackRightLegOffset = new(-0.125f, 0, -0.0625f);
    private static readonly Vector3 BackLeftLegOffset = new(-0.125f, 0, 0.0625f);

    private readonly MobAnimator mAnim = new(MAX_LEG_SWING, WALK_ANIM_SPEED);
    private readonly IRenderHandle? mHeadModel;
    private readonly IRenderHandle? mLegModel;

    protected QuadrupedRig Rig { get; }
    protected IRenderHandle? BodyModel { get; }

    public override SpawnGroup SpawnGroup => SpawnGroup.Passive;
    public override bool CanDespawn => true;
    public override bool IsPhysicallySolid => true;

    public override float Width => 0.9f;
    public override float Scale => 4f;
    public override float WalkSpeed => 2f;
    public override int Health { get; set; } = 10;

    protected QuadrupedEntity(Vector3 position, QuadrupedRig rig)
    {
        Rig = rig;
        Position = position;
        InitShader();
        BodyModel = LoadPart(rig.Body);
        mHeadModel = LoadPart(rig.Head);
        mLegModel = LoadPart(rig.Leg);
        CurrentAI = new PassiveEntityAi(this);
    }

    public override void Tick(World world)
    {
        base.Tick(world);
        CurrentAI?.Tick(world);
        UpdateAnimation();
    }

    protected override void TickProxyAnimation() => UpdateAnimation();

    private void UpdateAnimation()
    {
        mAnim.TickWalk(Velocity);
        if (Rig.HeadPivot != null)
        {
            mAnim.TickHeadLook(this, Rig.HeadOffset.Y * Scale);
        }
    }

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        Matrix4x4 baseMvp = Matrix4x4.CreateScale(Scale) * DeathRoll() * Matrix4x4.CreateRotationY(Yaw) *
                            Matrix4x4.CreateTranslation(Position) * view * projection;

        DrawBody(baseMvp);

        Matrix4x4 headLocal = Rig.HeadPivot is { } headPivot
            ? Jointed(Matrix4x4.CreateRotationZ(mAnim.HeadPitch) * Matrix4x4.CreateRotationY(mAnim.HeadYaw),
                headPivot, Rig.HeadOffset)
            : Matrix4x4.CreateTranslation(Rig.HeadOffset);
        DrawPart(mHeadModel, headLocal * baseMvp);

        float swing = mAnim.Swing();
        DrawLeg(swing, FrontLeftLegOffset, baseMvp);
        DrawLeg(swing, BackRightLegOffset, baseMvp);
        DrawLeg(-swing, FrontRightLegOffset, baseMvp);
        DrawLeg(-swing, BackLeftLegOffset, baseMvp);
    }

    protected virtual void DrawBody(Matrix4x4 baseMvp) =>
        DrawPart(BodyModel, Matrix4x4.CreateTranslation(Rig.BodyOffset) * baseMvp);

    private void DrawLeg(float swingAngle, Vector3 offset, Matrix4x4 baseMvp) =>
        DrawPart(mLegModel, Jointed(Matrix4x4.CreateRotationZ(swingAngle), Rig.LegPivot, offset) * baseMvp);
}
