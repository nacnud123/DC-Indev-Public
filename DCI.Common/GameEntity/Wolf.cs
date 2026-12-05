using DCI.Core;
using DCI.Rendering;
using DCI.GameEntity.AI;
using DCI.Net;
using DCI.Terrain;

namespace DCI.GameEntity;

/// <summary>Wolf: body, head and legs animated part by part, like the pig</summary>
public class Wolf : Entity
{
    public override bool CanDespawn => !IsTame;
    public override void WriteSave(Saving.SavedEntity saved)
    {
        if (!IsTame)
            return;

        saved.WolfOwner = WolfAI.OwnerName;
        saved.IsSitting = WolfAI.IsSitting;
    }

    public override void ReadSave(Saving.SavedEntity saved)
    {
        if (saved.WolfOwner != "")
        {
            WolfAI.LoadTame(saved.WolfOwner, saved.IsSitting);
        }
    }

    protected override string? SoundFolder => "Wolf";
    protected override string IdleKind => WolfAI.State == WolfAi.WolfState.Angry ? "Growl" : "Bark";

    public override bool IsPhysicallySolid => true;

    public WolfAi WolfAI => (WolfAi)CurrentAI;

    private const string BODY_MODEL = "Resources/Entities/Wolf/WolfBody/WolfBody.obj";
    private const string BODY_TEXTURE = "Resources/Entities/Wolf/WolfBody/texture.png";
    private const string TAME_BODY_TEXTURE = "Resources/Entities/Wolf/WolfBody/texture_tame.png";
    private const string HEAD_MODEL = "Resources/Entities/Wolf/WolfHead/WolfHead.obj";
    private const string HEAD_TEXTURE = "Resources/Entities/Wolf/WolfHead/Head.png";
    private const string ANGRY_HEAD_TEXTURE = "Resources/Entities/Wolf/WolfHead/Head_angry.png";
    private const string LEG_MODEL = "Resources/Entities/Wolf/WolfLeg/WolfLeg.obj";
    private const string LEG_TEXTURE = "Resources/Entities/Wolf/WolfLeg/Leg.png";

    private static readonly Vector3 BodyOffset = Vector3.Zero;
    private static readonly Vector3 HeadOffset = Vector3.Zero;
    private static readonly Vector3 FrontRightLegOffset = Vector3.Zero;
    private static readonly Vector3 FrontLeftLegOffset = new(0f, 0f, -0.2f);
    private static readonly Vector3 BackRightLegOffset = new(-0.4f, 0f, 0f);
    private static readonly Vector3 BackLeftLegOffset = new(-0.4f, 0f, -0.2f);

    private static readonly Vector3 HeadPivot = new(0.25f, 0.5f, 0f);
    private static readonly Vector3 LegPivot = new(0.15f, 0.3f, 0.1f);

    private static readonly Vector3 SitPivot = new(0.18f, 0.3f, 0f);
    private const float SIT_ANGLE = 0.49f;
    private static readonly Vector3 BackLegHip = new(-0.25f, 0.3f, 0.1f);

    private const float MAX_LEG_SWING = MathF.PI / 4f;
    private const float WALK_ANIM_SPEED = 6f;
    private readonly MobAnimator mAnim = new(MAX_LEG_SWING, WALK_ANIM_SPEED);

    private readonly IRenderHandle? mBodyModel;
    private readonly IRenderHandle? mTameBodyModel;
    private readonly IRenderHandle? mHeadModel;
    private readonly IRenderHandle? mAngryHeadModel;
    private readonly IRenderHandle? mLegModel;


    public override float Width => 0.6f;
    public override float Height => 0.85f;
    public override float WalkSpeed => 3f;
    public override int Health { get; set; } = 8;

    public Wolf(Vector3 position)
    {
        Position = position;
        InitShader();
        mBodyModel = RenderBackend.Current.LoadModel(BODY_MODEL, BODY_TEXTURE);
        mTameBodyModel = RenderBackend.Current.LoadModel(BODY_MODEL, TAME_BODY_TEXTURE);
        mHeadModel = RenderBackend.Current.LoadModel(HEAD_MODEL, HEAD_TEXTURE);
        mAngryHeadModel = RenderBackend.Current.LoadModel(HEAD_MODEL, ANGRY_HEAD_TEXTURE);
        mLegModel = RenderBackend.Current.LoadModel(LEG_MODEL, LEG_TEXTURE);
        CurrentAI = new WolfAi(this);
    }

    public override void Tick(World world)
    {
        base.Tick(world);
        CurrentAI.Tick(world);
        UpdateAnimation();
    }

    protected override void TickProxyAnimation() => UpdateAnimation();

    private void UpdateAnimation()
    {
        mAnim.TickWalk(Velocity);
        mAnim.TickHeadLook(this, HeadOffset.Y * Scale);
    }

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        Matrix4x4 entityBase = Matrix4x4.CreateScale(Scale) * DeathRoll() * Matrix4x4.CreateRotationY(Yaw) * Matrix4x4.CreateTranslation(Position);
        Matrix4x4 vp = view * projection;

        var state = WolfAI.State;
        bool sitting = WolfAI.IsSitting;

        Matrix4x4 sit = sitting
            ? Matrix4x4.CreateTranslation(-SitPivot) * Matrix4x4.CreateRotationZ(SIT_ANGLE) * Matrix4x4.CreateTranslation(SitPivot)
            : Matrix4x4.Identity;
        Vector3 headLift = Vector3.Transform(HeadPivot, sit) - HeadPivot;

        DrawPart(state == WolfAi.WolfState.Tame ? mTameBodyModel : mBodyModel,
            Matrix4x4.CreateTranslation(BodyOffset) * sit * entityBase * vp);

        Matrix4x4 headLocal = Jointed(Matrix4x4.CreateRotationZ(mAnim.HeadPitch) * Matrix4x4.CreateRotationY(mAnim.HeadYaw), HeadPivot, HeadOffset + headLift);
        DrawPart(state == WolfAi.WolfState.Angry ? mAngryHeadModel : mHeadModel, headLocal * entityBase * vp);

        if (sitting)
        {
            DrawLeg(0f, FrontLeftLegOffset, entityBase, vp);
            DrawLeg(0f, FrontRightLegOffset, entityBase, vp);

            Vector3 hip = Vector3.Transform(BackLegHip, sit);
            DrawFoldedLeg(BackRightLegOffset, hip, entityBase, vp);
            DrawFoldedLeg(BackLeftLegOffset, hip, entityBase, vp);
            return;
        }

        float swing1 = mAnim.Swing();
        float swing2 = mAnim.Swing(MathF.PI);
        DrawLeg(swing1, FrontLeftLegOffset, entityBase, vp);
        DrawLeg(swing1, BackRightLegOffset, entityBase, vp);
        DrawLeg(swing2, FrontRightLegOffset, entityBase, vp);
        DrawLeg(swing2, BackLeftLegOffset, entityBase, vp);
    }

    private void DrawFoldedLeg(Vector3 offset, Vector3 hip, Matrix4x4 entityBase, Matrix4x4 vp)
    {
        Vector3 meshHip = LegPivot;
        Matrix4x4 legLocal = Matrix4x4.CreateTranslation(-meshHip)
            * Matrix4x4.CreateRotationZ(MathF.PI / 2f)
            * Matrix4x4.CreateTranslation(hip + new Vector3(0f, 0f, offset.Z));
        DrawPart(mLegModel, legLocal * entityBase * vp);
    }

    private void DrawLeg(float swingAngle, Vector3 offset, Matrix4x4 entityBase, Matrix4x4 vp)
    {
        Matrix4x4 legLocal = Jointed(Matrix4x4.CreateRotationZ(swingAngle), LegPivot, offset);
        DrawPart(mLegModel, legLocal * entityBase * vp);
    }

    public override void TakeDamage(int amount)
    {
        base.TakeDamage(amount);

        if (IsAlive && !IsRemoteProxy)
        {
            WolfAI.OnHurtBy(GameContext.Current.GetWorld, CurrentAttacker);
        }
    }

    public bool IsTame => WolfAI.State == WolfAi.WolfState.Tame;

    public bool OnBoneFed(Player player)
    {
        if (WolfAI.State != WolfAi.WolfState.Wild)
            return false;

        bool tamed = WolfAI.TryTame(player, GameContext.Current.GameRandom);
        GameContext.Current.PlayEffect(EffectId.TameResult,
            new Vector3i((int)MathF.Floor(Position.X), (int)MathF.Floor(Position.Y), (int)MathF.Floor(Position.Z)), tamed ? 1 : 0);
        return true;
    }

    public bool TryFeed(int amount)
    {
        if (!IsTame || Health >= MAX_TAME_HEALTH)
            return false;

        Health = Math.Min(MAX_TAME_HEALTH, Health + amount);
        return true;
    }

    private const int MAX_TAME_HEALTH = 20;

    public override bool OnInteract(Player by)
    {
        if (!WolfAI.IsOwnedBy(by))
            return false;

        WolfAI.ToggleSitting();
        return true;
    }
}
