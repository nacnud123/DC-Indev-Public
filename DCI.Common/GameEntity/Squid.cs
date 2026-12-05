using DCI.Core;
using DCI.Rendering;
using DCI.GameEntity.AI;
using DCI.Items;
using DCI.Terrain;

namespace DCI.GameEntity;

public class Squid : Entity
{
    private static readonly Vector3 Pivot = new(0f, 0.6f, 0f);

    private const string BODY_MODEL = "Resources/Entities/Squid/Squid.obj";
    private const string BODY_TEXTURE = "Resources/Entities/Squid/texture.png";
    private const string LEG_MODEL = "Resources/Entities/Squid/Leg/SquidLeg.obj";
    private const string LEG_TEXTURE = "Resources/Entities/Squid/Leg/texture.png";

    private const int LEG_COUNT = 8;
    private const float LEG_RING_RADIUS = 0.3f;
    private const float LEG_TOP = 0.25f;
    private static readonly Vector3 LegPivot = new(0f, 0.15625f, 0f);

    private const float MAX_FLARE = MathF.PI / 4f;
    private const float FLARE_CLOSE_EASE = 0.5f;
    private const float FLARE_OPEN_EASE = 0.1f;
    private const float FLOP_RATE = 0.3f;

    private readonly IRenderHandle? mLegModel;
    private float mFlare, mPrevFlare;
    private int mAgeTicks;

    private const float TILT_MIN_SPEED = 0.3f;
    private const float TILT_EASE = 0.1f;
    private const float BEACHED_TILT_EASE = 0.05f;

    private const float SPIN_RATE = 0.08f;
    private const float FULL_SPEED = 3.5f;

    private Vector3 mTilt = Vector3.UnitY, mPrevTilt = Vector3.UnitY;
    private float mSpin, mPrevSpin;

    public override bool CanDespawn => true;
    public override bool IsPhysicallySolid => true;

    public override float Width => 0.95f;
    public override float Height => 0.95f;
    public override int Health { get; set; } = 10;

    protected override bool HasGravity => CurrentAI is not SwimAi { IsInWater: true };

    public Squid(Vector3 position)
    {
        this.Position = position;
        InitShader();
        Model = RenderBackend.Current.LoadModel(BODY_MODEL, BODY_TEXTURE);
        mLegModel = RenderBackend.Current.LoadModel(LEG_MODEL, LEG_TEXTURE);
        CurrentAI = new SwimAi(this);
    }

    public override void Tick(World world)
    {
        base.Tick(world);
        CurrentAI.Tick(world);
        TickPose(world);
    }

    protected override void TickProxyAnimation()
    {
        if (GameContext.Current?.GetWorld is { } world)
        {
            TickPose(world);
        }
    }

    /// <summary>Mantle first toward wherever it's going, spinning as it swims; beached, it slumps onto its side</summary>
    private void TickPose(World world)
    {
        mPrevTilt = mTilt;
        mPrevSpin = mSpin;
        mPrevFlare = mFlare;
        mAgeTicks++;

        float speed = Velocity.Length();
        bool inWater = FluidAt(world, Position + new Vector3(0f, 0.3f, 0f)) == BlockType.Water;

        Vector3 target;
        float ease;

        if (inWater)
        {
            target = speed > TILT_MIN_SPEED ? Velocity / speed : Vector3.UnitY;
            ease = TILT_EASE;
            mSpin += SPIN_RATE * MathF.Min(speed / FULL_SPEED, 1f);
        }
        else
        {
            // Beached, the tentacles flop open and shut
            float flop = MathF.Abs(MathF.Sin(mAgeTicks * FLOP_RATE)) * MAX_FLARE;
            mFlare += (flop - mFlare) * FLARE_CLOSE_EASE;

            var flat = new Vector3(mTilt.X, 0f, mTilt.Z);
            target = flat.LengthSquared() > 1e-4f ? Vector3.Normalize(flat) : Vector3.UnitX;
            ease = BEACHED_TILT_EASE;
        }

        // In water the burst of a stroke closes the tentacles, then they spread again as it slows
        if (inWater)
        {
            float flareTarget = (1f - MathF.Min(speed / FULL_SPEED, 1f)) * MAX_FLARE;
            mFlare += (flareTarget - mFlare) * (flareTarget < mFlare ? FLARE_CLOSE_EASE : FLARE_OPEN_EASE);
        }

        // Easing between opposite directions passes through zero, so keep the old tilt for that tick
        var next = Vector3.Lerp(mTilt, target, ease);
        if (next.LengthSquared() > 1e-6f)
            mTilt = Vector3.Normalize(next);
    }

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        if (Model == null)
            return;

        var tilt = Vector3.Lerp(mPrevTilt, mTilt, PartialTick);
        tilt = tilt.LengthSquared() > 1e-6f ? Vector3.Normalize(tilt) : mTilt;
        float spin = mPrevSpin + (mSpin - mPrevSpin) * PartialTick;

        var mvp = Matrix4x4.CreateTranslation(-Pivot)
                  * Matrix4x4.CreateRotationY(spin)
                  * RotationFromUp(tilt)
                  * Matrix4x4.CreateTranslation(Pivot)
                  * DeathRoll()
                  * Matrix4x4.CreateTranslation(Position) * view * projection;

        DrawPart(Model, mvp);

        float flare = mPrevFlare + (mFlare - mPrevFlare) * PartialTick;
        for (int i = 0; i < LEG_COUNT; i++)
        {
            float angle = i * MathF.Tau / LEG_COUNT;
            var top = new Vector3(MathF.Cos(angle) * LEG_RING_RADIUS, LEG_TOP, MathF.Sin(angle) * LEG_RING_RADIUS);

            // Swing the tip out along +X, then turn that outward to face this tentacle's spot on the ring
            var rotation = Matrix4x4.CreateRotationZ(flare) * Matrix4x4.CreateRotationY(-angle);
            DrawPart(mLegModel, Jointed(rotation, LegPivot, top - LegPivot) * mvp);
        }
    }

    private static Matrix4x4 RotationFromUp(Vector3 dir)
    {
        var axis = Vector3.Cross(Vector3.UnitY, dir);
        float sin = axis.Length();
        float cos = Vector3.Dot(Vector3.UnitY, dir);

        if (sin < 1e-5f)
            return cos > 0f ? Matrix4x4.Identity : Matrix4x4.CreateRotationX(MathF.PI);

        return Matrix4x4.CreateFromAxisAngle(axis / sin, MathF.Atan2(sin, cos));
    }

    public override void TakeDamage(int amount)
    {
        base.TakeDamage(amount);
        if (!IsAlive)
        {
            DroppedItemEntity.SpawnEach(GameContext.Current.GetWorld, Position, ItemStack.FromItem(ItemType.InkSac, GameContext.Current.GameRandom.Next(1, 4)));
        }
    }
}
