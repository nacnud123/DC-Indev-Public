using DCI.Core;
using DCI.Rendering;
using DCI.Terrain;

namespace DCI.GameEntity;

public sealed record HumanoidRig(
    ModelAsset Body,
    ModelAsset Head,
    ModelAsset Leg,
    ModelAsset Arm,
    Vector3 BodyOffset,
    Vector3 HeadOffset,
    Vector3 LeftLegOffset,
    Vector3 RightLegOffset,
    Vector3 LeftArmOffset,
    Vector3 RightArmOffset,
    Vector3 LegPivot,
    Vector3 ArmPivot,
    float ArmAngle,
    bool AnimatedArms = true);

public abstract class HumanoidEntity : Entity
{
    private const float MAX_LIMB_SWING = MathF.PI / 4f;
    private const float WALK_ANIM_SPEED = 6f;
    private const float IDLE_BOB = .05f;
    private const float IDLE_BOB_SPEED = .067f;
    private const float ATTACK_LIFT = MathF.PI / 3f;

    private readonly MobAnimator mAnim = new(MAX_LIMB_SWING, WALK_ANIM_SPEED);
    private readonly IRenderHandle? mBodyModel;
    private readonly IRenderHandle? mHeadModel;
    private readonly IRenderHandle? mLegModel;
    private readonly IRenderHandle? mArmModel;

    protected HumanoidRig Rig { get; }
    protected virtual bool BurnsInSunlight => false;

    public override bool IsMonster => true;
    public override bool CanDespawn => true;
    public override bool IsPhysicallySolid => true;

    public override float Width => 0.6f;
    public override float Height => 1.8f;
    public override int Health { get; set; } = 20;

    protected HumanoidEntity(Vector3 position, HumanoidRig rig)
    {
        Rig = rig;
        Position = position;
        InitShader();
        mBodyModel = LoadPart(rig.Body);
        mHeadModel = LoadPart(rig.Head);
        mLegModel = LoadPart(rig.Leg);
        mArmModel = rig.Arm == rig.Leg ? mLegModel : LoadPart(rig.Arm);
    }

    public override void Tick(World world)
    {
        base.Tick(world);
        if (BurnsInSunlight)
        {
            BurnInSunlight(world);
        }
        CurrentAI?.Tick(world);
        mAnim.TickWalk(Velocity);
    }

    protected override void TickProxyAnimation() => mAnim.TickWalk(Velocity);

    public override void StartArmSwing() => mAnim.StartAttackSwing();

    private void BurnInSunlight(World world)
    {
        if (!MobSpawner.IsDaytime())
            return;

        int hx = (int)MathF.Floor(Position.X);
        int hy = (int)MathF.Floor(Position.Y + Height);
        int hz = (int)MathF.Floor(Position.Z);
        if (world.GetSkyLight(hx, hy, hz) == Chunk.MAX_LIGHT)
            FireTimer = MathF.Max(FireTimer, 2f);
    }

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        Matrix4x4 baseMvp = Matrix4x4.CreateScale(Scale) * DeathRoll() * Matrix4x4.CreateRotationY(Yaw) *
                            Matrix4x4.CreateTranslation(Position) * view * projection;

        DrawPart(mBodyModel, Matrix4x4.CreateTranslation(Rig.BodyOffset) * baseMvp);
        DrawPart(mHeadModel, Matrix4x4.CreateTranslation(Rig.HeadOffset) * baseMvp);

        float swing = mAnim.Swing();
        DrawLimb(mLegModel, swing, Rig.LeftLegOffset, Rig.LegPivot, baseMvp);
        DrawLimb(mLegModel, -swing, Rig.RightLegOffset, Rig.LegPivot, baseMvp);

        float lift = 0f, bob = 0f;
        if (Rig.AnimatedArms)
        {
            bob = MathF.Sin(mAnim.Age(PartialTick) * IDLE_BOB_SPEED) * IDLE_BOB;
            lift = mAnim.AttackLift(PartialTick) * ATTACK_LIFT;
        }
        DrawLimb(mArmModel, Rig.ArmAngle + lift + bob, Rig.LeftArmOffset, Rig.ArmPivot, baseMvp);
        DrawLimb(mArmModel, Rig.ArmAngle + lift - bob, Rig.RightArmOffset, Rig.ArmPivot, baseMvp);

        DrawHeldItem(baseMvp, lift + bob);
    }

    protected virtual void DrawHeldItem(Matrix4x4 baseMvp, float leftArmSwing) { }

    private static void DrawLimb(IRenderHandle? model, float angle, Vector3 offset, Vector3 pivot, Matrix4x4 baseMvp) =>
        DrawPart(model, Jointed(Matrix4x4.CreateRotationZ(angle), pivot, offset) * baseMvp);
}
