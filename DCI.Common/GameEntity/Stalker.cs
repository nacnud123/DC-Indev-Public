using DCI.Rendering;
using DCI.Core;
using DCI.GameEntity.AI;
using DCI.Items;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.GameEntity;

/// <summary>Hostile mob built from body, head and four legs; walks at the player with StalkerAi, then lights a fuse and explodes</summary>
public class Stalker : Entity
{
    public override bool IsMonster => true;
    public override SpawnGroup SpawnGroup => SpawnGroup.Hostile;
    public override bool CanDespawn => true;
    public override void WriteSave(Saving.SavedEntity saved) => saved.IsPowered = IsPowered;
    public override void ReadSave(Saving.SavedEntity saved) => IsPowered = saved.IsPowered;

    protected override string? SoundFolder => "Stalker";
    protected override bool TakesFallDamage => true;

    public override bool IsPhysicallySolid => true;

    private const string BODY_MODEL = "Resources/Entities/Stalker/StalkerBody/StalkerBody.obj";
    private const string BODY_TEXTURE = "Resources/Entities/Stalker/StalkerBody/StalkerBody.png";
    private const string HEAD_MODEL = "Resources/Entities/Stalker/StalkerHead/StalkerHead.obj";
    private const string HEAD_TEXTURE = "Resources/Entities/Stalker/StalkerHead/Head.png";
    private const string LEG_MODEL = "Resources/Entities/Stalker/StalkerLeg/StalkerLeg.obj";
    private const string LEG_TEXTURE = "Resources/Entities/Stalker/StalkerLeg/StalkerLeg.png";

    private static readonly Vector3 BodyOffset = new(.03f, 0.0625f, 0.03125f);
    private static readonly Vector3 HeadOffset = new(0f, 0.25f, 0.03125f);
    private static readonly Vector3 FrontRightLegOffset = new(0f, 0f, -0.0625f);
    private static readonly Vector3 FrontLeftLegOffset = new(-0.0625f, 0f, -0.0625f);
    private static readonly Vector3 BackRightLegOffset = new(0f, 0f, 0.0625f);
    private static readonly Vector3 BackLeftLegOffset = new(-0.0625f, 0f, 0.0625f);

    private static readonly Vector3 HeadPivot = new(0f, 0.0625f, 0f);
    private static readonly Vector3 LegPivot = new(0f, 0.0625f, 0f);

    private const float MAX_LEG_SWING = MathF.PI / 4f;
    private const float WALK_ANIM_SPEED = 6f;
    private readonly MobAnimator mAnim = new(MAX_LEG_SWING, WALK_ANIM_SPEED);

    private const float FUSE_RANGE = 3f;
    private const float FUSE_DURATION = 1.5f;
    private const float ABORT_RANGE = 5f;

    private const float FLASH_INTERVAL_START = 0.4f;
    private const float FLASH_INTERVAL_END = 0.07f;

    private const float EXPLOSION_SIZE = 3f;

    private readonly IRenderHandle? mBodyModel;
    private readonly IRenderHandle? mHeadModel;
    private readonly IRenderHandle? mLegModel;

    private bool mIsFuseActive;
    private float mFuseTimer;
    private float mFlashTimer;
    private bool mIsFlashOn;

    public override float Width => 0.6f;

    public override float Height => 1.7f;

    public override float Scale => 4f;

    public override float WalkSpeed => 2.5f;

    public override int Health { get; set; } = 20;

    private StalkerAi mStalkerAi = null!;

    public Stalker(Vector3 position)
    {
        Position = position;
        InitShader();
        mBodyModel = RenderBackend.Current.LoadModel(BODY_MODEL, BODY_TEXTURE);
        mHeadModel = RenderBackend.Current.LoadModel(HEAD_MODEL, HEAD_TEXTURE);
        mLegModel = RenderBackend.Current.LoadModel(LEG_MODEL, LEG_TEXTURE);
        mStalkerAi = new StalkerAi(this);
        CurrentAI = mStalkerAi;
    }

    public override void Tick(World world)
    {
        base.Tick(world);

        float dt = TickSystem.TICK_DURATION;
        var target = world.NearestPlayerTo(Position);
        if (target == null)
            return;

        Vector3 playerPos = target.Position;
        float distToPlayer = (playerPos - Position).Length();

        UpdateFuse(world, distToPlayer, dt);

        if (!IsAlive)
            return;

        mStalkerAi.IsFuseActive = mIsFuseActive;
        CurrentAI!.Tick(world);

        UpdateAnimation();
    }

    /// <summary>Fuse states: idle, lit while the player is close, then explode or cancel if they back away</summary>
    private void UpdateFuse(World world, float distToPlayer, float dt)
    {
        if (!mIsFuseActive)
        {
            if (distToPlayer <= FUSE_RANGE)
            {
                mIsFuseActive = true;
                mFuseTimer = FUSE_DURATION;
                mFlashTimer = FLASH_INTERVAL_START;
                int vol = Proximity(distToPlayer, 20f, GameContext.Current.AudioManager.SfxVol);
                GameContext.Current.AudioManager.PlayAudio("Resources/Audio/TNTHiss.ogg", vol);
            }

            return;
        }

        if (distToPlayer > ABORT_RANGE)
        {
            mIsFuseActive = false;
            mIsFlashOn = false;
            return;
        }

        mFuseTimer -= dt;

        float t = MathF.Max(0f, 1f - mFuseTimer / FUSE_DURATION);
        float flashInterval = (FLASH_INTERVAL_START + (FLASH_INTERVAL_END - FLASH_INTERVAL_START) * t);
        mFlashTimer -= dt;
        if (mFlashTimer <= 0f)
        {
            mFlashTimer = flashInterval;
            mIsFlashOn = !mIsFlashOn;
        }

        SetWalkVelocity(0f, Velocity.Y, 0f);

        if (!(mFuseTimer <= 0f))
            return;

        Explode(world);
        Despawn();
    }

    protected override void TickProxyAnimation() => UpdateAnimation();

    private void UpdateAnimation()
    {
        mAnim.TickWalk(Velocity);
    }

    public bool IsPowered { get; set; }

    public override void OnStruckByLightning()
    {
        if (IsPowered || !IsAlive)
            return;

        IsPowered = true;
        GameContext.Current.NotifyVariantChanged(this);
    }

    private static readonly Vector3 PoweredTint = new(0.6f, 0.8f, 1.6f);

    private void Explode(World world)
    {
        ExplosionUtil.Trigger(world, Position + new Vector3(0f, Height * 0.5f, 0f),
            IsPowered ? EXPLOSION_SIZE * 2f : EXPLOSION_SIZE, this);
    }

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        if (mIsFuseActive)
        {
            RenderBackend.Current.SetFloat("uHitFlash", mIsFlashOn ? 0.85f : 0f);
        }

        if (IsPowered)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(Environment.TickCount64 / 150f);
            RenderBackend.Current.SetVector3("uTint", Vector3.Lerp(Vector3.One, PoweredTint, pulse));
        }

        Matrix4x4 entityBase = Matrix4x4.CreateScale(Scale) * DeathRoll() * Matrix4x4.CreateRotationY(Yaw) *
                             Matrix4x4.CreateTranslation(Position);
        Matrix4x4 vp = view * projection;

        DrawPart(mBodyModel, Matrix4x4.CreateTranslation(BodyOffset) * entityBase * vp);
        DrawPart(mHeadModel, Matrix4x4.CreateTranslation(HeadOffset) * entityBase * vp);

        float swing1 = mAnim.Swing();
        float swing2 = mAnim.Swing(MathF.PI);
        DrawLeg(swing1, FrontLeftLegOffset, entityBase, vp);
        DrawLeg(swing1, BackRightLegOffset, entityBase, vp);
        DrawLeg(swing2, FrontRightLegOffset, entityBase, vp);
        DrawLeg(swing2, BackLeftLegOffset, entityBase, vp);

        RenderBackend.Current.SetVector3("uTint", Vector3.One);
    }

    private void DrawLeg(float swingAngle, Vector3 offset, Matrix4x4 entityBase, Matrix4x4 vp)
    {
        Matrix4x4 legLocal = Jointed(Matrix4x4.CreateRotationZ(swingAngle), LegPivot, offset);
        DrawPart(mLegModel, legLocal * entityBase * vp);
    }

    private static readonly ItemType[] MusicDiscs = [ItemType.RecordCruise, ItemType.RecordRain];

    private void DropMusicDisc()
    {
        var disc = MusicDiscs[GameContext.Current.GameRandom.Next(MusicDiscs.Length)];
        DroppedItemEntity.SpawnEach(GameContext.Current.GetWorld, Position, ItemStack.FromItem(disc));
    }

    public override void TakeDamage(int amount)
    {
        base.TakeDamage(amount);
        // Dropped before the volume check, so a mob killed out of earshot still drops
        if (!IsAlive)
        {
            DropFew(ItemType.Sulfur);
            if (CurrentAttacker is Skeleton)
            {
                DropMusicDisc();
            }
        }
        var audio = GameContext.Current.AudioManager;
        float dist = World?.DistanceToNearestPlayer(Position) ?? float.MaxValue;
        int vol = Proximity(dist, 20f, audio.SfxVol);

        if (vol <= 0)
            return;

        if (!IsAlive)
        {
            audio.PlayBlockBreakSound(BlockBreakMaterial.Sand);
        }
        else
        {
            audio.PlayBlockContactSound(BlockBreakMaterial.Sand, vol);
        }
    }

    public override void Dispose()
    {
    }
}