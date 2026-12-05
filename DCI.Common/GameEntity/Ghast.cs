using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain;

namespace DCI.GameEntity;

/// <summary>Nether flyer: hovers a dozen blocks from the player and lobs fireballs when it has line of sight</summary>
public class Ghast : Entity
{
    public override bool IsMonster => true;
    public override bool CanDespawn => true;
    protected override string? SoundFolder => "Ghast";

    public override float SoundRange => 160f;

    public override bool IsPhysicallySolid => true;
    public override bool IsFireImmune => true;
    public override float ShadowSize => 0f;
    protected override bool HasGravity => false;
    protected override bool HasDeathAnimation => true;
    public override float Width => 4f;
    public override float Height => 4f;
    public override float Scale => 4f;
    public override int Health { get; set; } = 10;

    private const float FLY_SPEED = 2f;
    private const float SIGHT = 64f;
    private const float PREFERRED_MIN = 8f, PREFERRED_MAX = 14f;
    private const int CHARGE_TICKS = 20;
    private const int COOLDOWN_TICKS = 60;

    private int mCooldown = COOLDOWN_TICKS;
    private int mCharge;
    private Vector3 mDrift;
    private int mDriftTimer;

    private readonly IRenderHandle? mModelFiring;
    
    private bool mIsNetCharging;
    private bool mWasCharging;
    public void SetChargingFromNetwork(bool charging) => mIsNetCharging = charging;
    public bool IsCharging => mIsNetCharging || mCharge > CHARGE_TICKS / 2;

    public Ghast(Vector3 position)
    {
        Position = position;
        InitShader();
        Model = RenderBackend.Current.LoadModel("Resources/Entities/Ghast/Ghast.obj", "Resources/Entities/Ghast/texture.png");
        // Optional: a missing texture throws on load, so without the file the mouth just never opens
        const string FIRING_TEXTURE = "Resources/Entities/Ghast/texture_fire.png";
        if (File.Exists(FIRING_TEXTURE))
            mModelFiring = RenderBackend.Current.LoadModel("Resources/Entities/Ghast/Ghast.obj", FIRING_TEXTURE);
    }

    private Vector3 Center => Position + new Vector3(0f, Height * 0.5f, 0f);

    public override void Tick(World world)
    {
        var target = world.NearestPlayerTo(Position);
        bool sees = target != null && target.IsAlive && (target.Position - Center).Length() < SIGHT
                    && HasLineOfSight(world, target.Position + new Vector3(0f, 1f, 0f));

        Vector3 want;
        if (sees)
        {
            var toward = target!.Position - Center;
            Yaw = MathF.Atan2(toward.X, toward.Z) - MathF.PI / 2f;

            float dist = toward.Length();
            var dir = toward / MathF.Max(dist, 0.001f);
            want = dist > PREFERRED_MAX ? dir : dist < PREFERRED_MIN ? -dir : Vector3.Zero;
            want += SideDrift();

            if (--mCooldown <= 0 && ++mCharge >= CHARGE_TICKS)
            {
                Shoot(world, target.Position + new Vector3(0f, 1f, 0f));
                mCharge = 0;
                mCooldown = COOLDOWN_TICKS;
            }
        }
        else
        {
            want = SideDrift() * 0.5f;
            mCooldown = COOLDOWN_TICKS;
            mCharge = 0;

            if (want.X * want.X + want.Z * want.Z > 0.01f)
                Yaw = MathF.Atan2(want.X, want.Z) - MathF.PI / 2f;
        }

        bool now = mCharge > CHARGE_TICKS / 2;
        if (now != mWasCharging)
        {
            mWasCharging = now;
            GameContext.Current.NotifyVariantChanged(this);
        }

        Velocity = Vector3.Lerp(Velocity, want * FLY_SPEED, 0.1f);
        base.Tick(world);
        FireTimer = 0f;
    }

    private Vector3 SideDrift()
    {
        if (--mDriftTimer <= 0)
        {
            var rng = GameContext.Current.GameRandom;
            mDrift = new Vector3(rng.NextSingle() - 0.5f, (rng.NextSingle() - 0.5f) * 0.5f, rng.NextSingle() - 0.5f);
            mDriftTimer = 40 + rng.Next(40);
        }

        return mDrift;
    }

    /// <summary>Blocks only: World.Raycast also hits entities, and this ghast's own box would block it</summary>
    private bool HasLineOfSight(World world, Vector3 to)
    {
        var d = to - Center;
        float len = d.Length();
        if (len < 0.01f)
            return true;

        return world.RaycastBlocksOnly(Center, d / len, len, solidOnly: true).Type != RaycastHitType.Block;
    }

    private void Shoot(World world, Vector3 at)
    {
        var dir = Vector3.Normalize(at - Center);
        var spawn = Center + dir * (Width * 0.5f + 0.75f) - new Vector3(0f, 0.5f, 0f);
        world.AddEntity(new FireballEntity(this, spawn, dir));
        PlayMobSound("Fireball");
    }

    public override void TakeDamage(int amount)
    {
        base.TakeDamage(amount);

        if (!IsAlive)
        {
            DropFew(ItemType.Sulfur);
        }
    }

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        var handle = IsCharging && mModelFiring != null ? mModelFiring : Model;
        if (handle == null)
            return;

        var mvp = Matrix4x4.CreateScale(Scale) * DeathRoll() * Matrix4x4.CreateRotationY(Yaw) *
                  Matrix4x4.CreateTranslation(Position) * view * projection;
        
        DrawPart(handle, mvp);
    }
}
