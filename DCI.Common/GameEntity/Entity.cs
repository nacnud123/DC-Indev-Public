using DCI.Audio;
using DCI.Core;
using DCI.GameEntity.AI;
using DCI.Net;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Utils;

namespace DCI.GameEntity;

public enum SpawnGroup
{
    None,
    Hostile,
    Passive
}

/// <summary>Base for anything that moves and isn't a block: position, velocity, gravity, collision, fall and fire damage, and model drawing</summary>
public class Entity
{
    // The entity shader lives on the render backend, since GL types can't cross into Common

    public static Vector3 LightDir = new(-0.5f, -1f, -0.3f);
    public static float AmbientStrength = 0.4f;
    public static float SunlightLevel = 1f;
    internal static Vector3 CameraPosition;
    internal static float PartialTick;

    internal static Vector3 ListenerPosition;
    internal static int SfxVol;
    internal static Action<Terrain.BlockBreakMaterial, int>? PlayStepSoundCallback;
    internal static Random? SharedRandom;

    public virtual bool IsTargetable => true;

    public virtual bool IsPunchable => IsTargetable;

    protected virtual bool OnPunched(Entity? attacker) => false;
    public virtual bool IsPhysicallySolid => false;

    public virtual bool IsMonster => false;

    public virtual SpawnGroup SpawnGroup => SpawnGroup.None;

    public virtual bool CanDespawn => false;

    public virtual void WriteSave(Saving.SavedEntity saved) { }

    public virtual void ReadSave(Saving.SavedEntity saved) { }
    public virtual float ShadowSize => 0.5f;
    protected virtual bool HasGravity => true;
    public virtual int Health { get; set; } = 100;
    public virtual float Width { get; set; } = 0.6f;
    public virtual float Height { get; set; } = 1.8f;
    public virtual float EyeHeight { get; set; } = 1.62f;
    public virtual float WalkSpeed { get; set; } = 4.317f;
    public virtual float SlowWalkSpeed { get; set; } = 2.1585f;
    public virtual float Scale { get; set; } = 1f;
    public virtual float JumpForce { get; set; }
    public float Yaw   { get; set; }
    public float Pitch { get; set; }
    public bool IsOnGround { get; protected set; }
    public bool HasCollidedHorizontally { get; private set; }
    public bool IsAlive { get; set; } = true;
    private float mHitFlashTimer = 0;
    const float HIT_FLASH_DURATION = 0.5f;
    private float mStepTimer;
    private const float STEP_INTERVAL = 0.5f;

    public float FireTimer { get; set; }
    public bool IsOnFire => FireTimer > 0f;
    private float mFireDamageTimer;
    private float mLavaDamageTimer;
    private float mSuffocateTimer;

    private const float SUFFOCATE_INTERVAL = 0.5f;

    public virtual bool IsFireImmune => false;

    private const int LAVA_DAMAGE = 4;
    private const float LAVA_DAMAGE_INTERVAL = 0.5f;
    private const float LAVA_FIRE_SECONDS = 15f;
    protected float mFallDistance;

    protected IRenderHandle? Model { get; set; }

    private Vector3 mPos;
    private Vector3 mVel;

    private Vector3 mPrevPos;
    private float mPrevYaw;
    /// <summary>False until the first tick, so an entity spawned between ticks draws where it is rather than sliding in from the origin</summary>
    private bool mHasPrev;

    private const float TELEPORT_DISTANCE_SQ = 4f * 4f;

    /// <summary>Boats, minecarts and the player blend their own previous pose; this keeps the base from blending them twice</summary>
    protected virtual bool InterpolatesItself => false;

    /// <summary>Called by World.TickEntities before every tick, frozen and dying entities included, so the previous pose never goes stale</summary>
    internal void BeginTick()
    {
        mPrevPos = mPos;
        mPrevYaw = Yaw;
        mHasPrev = true;
    }

    private bool ShouldInterpolate =>
        mHasPrev && !InterpolatesItself && Vector3.DistanceSquared(mPrevPos, mPos) < TELEPORT_DISTANCE_SQ;

    public Vector3 RenderPosition =>
        ShouldInterpolate ? Vector3.Lerp(mPrevPos, mPos, Math.Clamp(PartialTick, 0f, 1f)) : mPos;

    internal static float FogStart = float.MaxValue, FogEnd = float.MaxValue;
    internal static Vector3 FogColor;

    public Vector3 Position
    {
        get => mPos;
        set => mPos = value;
    }

    public Vector3 Velocity
    {
        get => mVel;
        set => mVel = value;
    }

    public EntityAi? CurrentAI;

    /// <summary>TODO: client and server ids both start at 1 and can collide when a client connects; needs an offset or server only ids</summary>
    private static int sNextId;
    public int Id { get; private set; } = Interlocked.Increment(ref sNextId);

    public Entity? Vehicle;
    public Entity? Rider;
    public virtual Vector3 RiderOffset => new(0f, Height * .6f, 0);

    public const int DEATH_TICKS = 20;
    protected virtual bool HasDeathAnimation => CurrentAI != null;
    public int DeathTicks;

    public const int STUCK_ARROW_TICKS = 60;
    public int StuckArrows;
    private int mStuckArrowTimer;

    public void TickStuckArrows()
    {
        if (StuckArrows <= 0)
        {
            mStuckArrowTimer = 0;
            return;
        }

        if (mStuckArrowTimer <= 0)
        {
            mStuckArrowTimer = STUCK_ARROW_TICKS;
        }

        if (--mStuckArrowTimer <= 0)
        {
            StuckArrows--;
        }
    }

    public void ClearStuckArrows()
    {
        StuckArrows = 0;
        mStuckArrowTimer = 0;
    }
    public bool IsDying => !IsAlive && HasDeathAnimation && DeathTicks < DEATH_TICKS;

    public void Despawn()
    {
        IsAlive = false;
        DeathTicks = DEATH_TICKS;
    }

    internal void AssignNetworkId(int id)
    {
        Id = id;
        HasNetworkId = true;
    }

    public bool HasNetworkId { get; private set; }

    public bool IsRemoteProxy;

    public World? World { get; internal set; }

    public Vector3 NetTargetPosition;

    /// <summary>How far a proxy moves toward its target each tick; high because updates arrive every tick while moving</summary>
    private const float PROXY_LERP = 0.6f;

    public void TickProxy(World world)
    {
        var delta = NetTargetPosition - mPos;

        // Animation code reads Velocity to decide whether the legs move, so give it the real one
        mVel = delta / TickSystem.TICK_DURATION;
        mPos += delta * PROXY_LERP;

        TickProxyAnimation();
    }

    protected virtual void TickProxyAnimation() { }

    public virtual void StartArmSwing() { }

    internal Vector3 LastSentPosition;
    internal int TicksSinceUpdate;

    /// <summary>Kept so subclass constructors compile; the backend creates the shader</summary>
    internal static void InitShader() { }

    /// <summary>Per tick values (converted to blocks per second); buoyancy beats gravity so things float to the surface and bob</summary>
    private const float FLUID_GRAVITY_PER_TICK = 0.02f;
    private const float FLUID_BUOYANCY_PER_TICK = 0.03f;
    private const float WATER_DRAG_PER_TICK = 0.8f;
    private const float LAVA_DRAG_PER_TICK = 0.5f;

    protected static BlockType FluidAt(World world, Vector3 position)
    {
        if (BlockFluid.ContainsPoint(world, BlockType.Water, position))
            return BlockType.Water;

        if (BlockFluid.ContainsPoint(world, BlockType.Lava, position))
            return BlockType.Lava;

        return BlockType.Air;
    }

    private bool IsHeadInSolidBlock(World world)
    {
        int x = (int)MathF.Floor(mPos.X);
        int y = (int)MathF.Floor(mPos.Y + Height * 0.9f);
        int z = (int)MathF.Floor(mPos.Z);

        return Physics.CollisionHeight(world, x, y, z) >= 1f && BlockRegistry.Get(world.GetBlock(x, y, z)).BlocksLight;
    }

    protected static bool ApplyFluidForces(World world, Vector3 position, ref Vector3 velocity)
    {
        var fluid = FluidAt(world, position);
        if (fluid == BlockType.Air)
            return false;

        float dt = TickSystem.TICK_DURATION;
        float drag = fluid == BlockType.Water ? WATER_DRAG_PER_TICK : LAVA_DRAG_PER_TICK;

        velocity.Y -= FLUID_GRAVITY_PER_TICK / dt;
        velocity.Y += FLUID_BUOYANCY_PER_TICK / dt;

        var flow = BlockFluid.FlowDirection(world,
            (int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), (int)MathF.Floor(position.Z),
            fluid);
        velocity += flow * (BlockFluid.FLOW_PUSH_PER_TICK / dt);

        velocity *= drag;
        return true;
    }

    /// <summary>Runs once per game tick: gravity, collision, fall and fire damage, footsteps; riders just follow</summary>
    public virtual void Tick(World world)
    {
        if (Vehicle is { IsAlive: false } deadMount)
        {
            Dismount();
            // Dismount's sideways step can land in a wall
            mPos = deadMount.Position;
        }
        if (Rider is { IsAlive: false })
            Rider = null;

        float dt = TickSystem.TICK_DURATION;

        TickIdleSound(dt);

        Vector3 actual = Vector3.Zero;
        if (Vehicle != null)
        {
            mPos = Vehicle.Position + Vehicle.RiderOffset;
            mVel = Vector3.Zero;
            mFallDistance = 0f;
        }
        else
        {
            actual = Move(world, dt);
        }

        if(mHitFlashTimer > 0)
            mHitFlashTimer -= dt;

        int fx = (int)MathF.Floor(mPos.X);
        int fy = (int)MathF.Floor(mPos.Y);
        int fz = (int)MathF.Floor(mPos.Z);
        var footBlock = world.GetBlock(fx, fy, fz);

        if (footBlock == BlockType.Water)
            mFallDistance = 0f;

        // Respects the fluid's level, so a mob in a shallow flow counts too
        var fluid = FluidAt(world, mPos);
        bool wet = footBlock == BlockType.Water || fluid == BlockType.Water;

        if (footBlock == BlockType.Fire && !IsFireImmune)
            FireTimer = MathF.Max(FireTimer, 8f);

        // Living mobs only: TNT and the like run through here too
        if (fluid == BlockType.Lava && CurrentAI != null && !IsFireImmune)
        {
            mLavaDamageTimer -= dt;
            if (mLavaDamageTimer <= 0f)
            {
                TakeDamage(LAVA_DAMAGE);
                mLavaDamageTimer = LAVA_DAMAGE_INTERVAL;
            }

            FireTimer = LAVA_FIRE_SECONDS;
        }
        else
        {
            mLavaDamageTimer = 0f;
        }

        if (CurrentAI != null && IsHeadInSolidBlock(world))
        {
            mSuffocateTimer -= dt;
            if (mSuffocateTimer <= 0f)
            {
                TakeDamage(1);
                mSuffocateTimer = SUFFOCATE_INTERVAL;
            }
        }
        else
        {
            mSuffocateTimer = 0f;
        }

        if (FireTimer > 0f)
        {
            if (wet || IsFireImmune)
            {
                FireTimer = 0f;
                mFireDamageTimer = 0f;
            }
            else
            {
                FireTimer -= dt;
                mFireDamageTimer -= dt;
                if (mFireDamageTimer <= 0f)
                {
                    TakeDamage(1);
                    mFireDamageTimer = 1f;
                }
            }
        }

        float hSpeed = MathF.Sqrt(actual.X * actual.X + actual.Z * actual.Z) / dt;
        if (IsOnGround && hSpeed > 0.1f)
        {
            mStepTimer -= dt;
            if (mStepTimer <= 0f)
            {
                mStepTimer = STEP_INTERVAL;
                var bx = (int)MathF.Floor(mPos.X);
                var by = (int)MathF.Floor(mPos.Y - 0.05f);
                var bz = (int)MathF.Floor(mPos.Z);
                var stepBlock = world.GetBlock(bx, by, bz);
                var mat = BlockRegistry.GetBlockBreakMaterial(stepBlock);

                int volume = Proximity((ListenerPosition - this.Position).Length(), 20f, SfxVol);
                PlayStepSoundCallback?.Invoke(mat, volume);
                BlockRegistry.Get(stepBlock).OnEntityWalking(world, bx, by, bz, SharedRandom ?? new Random());
            }
        }
        else
        {
            mStepTimer = 0;
        }
    }

    /// <summary>Gravity, collision and fall damage for one tick; returns the displacement actually applied</summary>
    private Vector3 Move(World world, float dt)
    {
        bool wasOnGround = IsOnGround;

        if (HasGravity && !ApplyFluidForces(world, mPos, ref mVel))
        {
            mVel.Y -= Physics.GRAVITY * dt;
            mVel.Y = MathF.Max(mVel.Y, -Physics.TERMINAL_VEL);
        }

        float preCollisionVelY = mVel.Y;
        Vector3 frameVelocity = mVel * dt;
        Vector3 actual = Physics.MoveWithCollision(world, GetBoundingBox(), frameVelocity);
        mPos += actual;

        HasCollidedHorizontally = MathF.Abs(actual.X) < MathF.Abs(frameVelocity.X) * .99f ||
                               MathF.Abs(actual.Z) < MathF.Abs(frameVelocity.Z) * .99f;
        CurrentAI?.TrackProgress(frameVelocity, actual);

        if (MathF.Abs(actual.Y) < MathF.Abs(frameVelocity.Y) * 0.99f)
        {
            if (mVel.Y < 0)
                IsOnGround = true;
            mVel.Y = 0;
        }
        else
        {
            IsOnGround = Physics.IsOnGround(world, GetBoundingBox());
        }

        if (IsOnGround && !wasOnGround)
        {
            if (mFallDistance > 0f)
            {
                Fall(world, mFallDistance);
                mFallDistance = 0f;
            }
        }
        else if (!IsOnGround && preCollisionVelY < 0f)
        {
            mFallDistance += -preCollisionVelY * dt;
        }

        return actual;
    }

    public void Render(World world, Matrix4x4 view, Matrix4x4 projection)
    {
        if (!IsAlive && !IsDying)
            return;

        if (!ShouldInterpolate)
        {
            RenderAtCurrentPose(world, view, projection);
            return;
        }

        // Every DrawModel override reads Position and Yaw, so the blended pose is swapped in for the draw and put back after,
        // rather than each of them having to know about interpolation
        var tickPos = mPos;
        float tickYaw = Yaw;
        float t = Math.Clamp(PartialTick, 0f, 1f);
        mPos = Vector3.Lerp(mPrevPos, tickPos, t);
        Yaw = LerpAngle(mPrevYaw, tickYaw, t);
        try
        {
            RenderAtCurrentPose(world, view, projection);
        }
        finally
        {
            mPos = tickPos;
            Yaw = tickYaw;
        }
    }

    private void RenderAtCurrentPose(World world, Matrix4x4 view, Matrix4x4 projection)
    {

        // Fully inside the fog it would draw as solid fog colour, so it isn't drawn at all
        var centre = mPos + new Vector3(0f, Height * .5f, 0f);
        if (IsLostInFog(centre, MathF.Max(Width, Height)))
            return;

        float fog = FogAmount(centre);

        var (skyLight, blockLight) = SmoothLight(world, centre);

        RenderBackend.Current.BeginEntity(IsDying ? 1f : GetFlashIntensity(), skyLight, blockLight, fog);

        DrawModel(view, projection);

        if (IsOnFire)
        {
            DrawFireBillboard(view, projection);
        }
    }

    /// <summary>Light at a point, blended between the block it's in and the next one up or down by how near it is to each, so an entity crossing
    /// a block boundary (an item bobbing at the water's surface) fades instead of flashing; light blocking cells hold no light, so they're left out</summary>
    private static (float Sky, float Block) SmoothLight(World world, Vector3 point)
    {
        int bx = (int)MathF.Floor(point.X), bz = (int)MathF.Floor(point.Z);

        // Light belongs to block centres, so blend between the centres either side of the point
        float fy = point.Y - 0.5f;
        int lower = (int)MathF.Floor(fy);
        float t = fy - lower;

        bool lowerOpen = !BlockRegistry.BlocksLight(world.GetBlock(bx, lower, bz));
        bool upperOpen = !BlockRegistry.BlocksLight(world.GetBlock(bx, lower + 1, bz));
        if (!lowerOpen && !upperOpen)
        {
            int by = (int)MathF.Floor(point.Y);
            return (world.GetSkyLight(bx, by, bz) / (float)Terrain.Chunk.MAX_LIGHT,
                world.GetBlockLight(bx, by, bz) / (float)Terrain.Chunk.MAX_LIGHT);
        }

        if (!lowerOpen)
            t = 1f;
        else if (!upperOpen)
            t = 0f;

        float sky = world.GetSkyLight(bx, lower, bz) * (1f - t) + world.GetSkyLight(bx, lower + 1, bz) * t;
        float block = world.GetBlockLight(bx, lower, bz) * (1f - t) + world.GetBlockLight(bx, lower + 1, bz) * t;
        return (sky / Terrain.Chunk.MAX_LIGHT, block / Terrain.Chunk.MAX_LIGHT);
    }

    protected Matrix4x4 DeathRoll()
    {
        if (IsAlive)
            return Matrix4x4.Identity;

        float f = MathF.Min(MathF.Sqrt(MathF.Max(0f, (DeathTicks + PartialTick - 1) / DEATH_TICKS * 1.6f)), 1f);
        return Matrix4x4.CreateRotationX(f * MathF.PI / 2f);
    }

    protected virtual void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        if (Model == null)
            return;

        Matrix4x4 mvp = Matrix4x4.CreateScale(Scale) * DeathRoll() * Matrix4x4.CreateRotationY(Yaw) * Matrix4x4.CreateTranslation(Position) * view * projection;
        DrawPart(Model, mvp);
    }

    public virtual void ApplyRiderInput(PlayerInput input)
    {
        
    }

    protected static Matrix4x4 Jointed(Matrix4x4 rotation, Vector3 pivot, Vector3 offset) =>
        Matrix4x4.CreateTranslation(-pivot) * rotation * Matrix4x4.CreateTranslation(pivot + offset);

    protected static IRenderHandle? LoadPart(ModelAsset asset) =>
        RenderBackend.Current.LoadModel(asset.Model, asset.Texture);

    protected static void DrawPart(IRenderHandle? model, Matrix4x4 mvp)
    {
        if (model == null)
            return;

        RenderBackend.Current.DrawModel(model, mvp);
    }

    protected static float LerpAngle(float a, float b, float t) => a + MathF.IEEERemainder(b - a, MathF.Tau) * t;

    private void DrawFireBillboard(Matrix4x4 view, Matrix4x4 projection)
    {
        float dx = CameraPosition.X - mPos.X;
        float dz = CameraPosition.Z - mPos.Z;
        float yaw = MathF.Atan2(dx, dz);

        Matrix4x4 mvp =
            Matrix4x4.CreateScale(Width * 1.5f, Height, 1f)
            * Matrix4x4.CreateRotationY(yaw)
            * Matrix4x4.CreateTranslation(mPos + new Vector3(0f, 0.3f, 0f))
            * view
            * projection;

        RenderBackend.Current.SetFloat("uHitFlash", 0f);
        RenderBackend.Current.SetFloat("uHurt", 0f);
        RenderBackend.Current.DrawFireBillboard(mvp);
    }

    protected virtual bool TakesFallDamage => false;

    protected static int FallDamage(float dist) => (int)MathF.Ceiling(dist - 3f);

    protected virtual void Fall(World world, float dist)
    {
        if (!TakesFallDamage)
            return;

        int damage = FallDamage(dist);
        if (damage > 0)
        {
            TakeDamage(damage);
        }
    }

    public virtual void OnStruckByLightning() { }

    protected void DropFew(Items.ItemType item) =>
        DroppedItemEntity.SpawnEach(GameContext.Current.GetWorld, Position,
            Items.ItemStack.FromItem(item, GameContext.Current.GameRandom.Next(3)));

    /// <summary>Hurt resistance: 20 ticks after a hit, and in the second half only a harder hit gets through</summary>
    private const int MAX_HURT_RESIST_TICKS = 20;
    private int mHurtResistTicks;
    private int mLastHurtAmount;

    internal void TickHurtResistance()
    {
        if (mHurtResistTicks > 0)
            mHurtResistTicks--;
    }

    protected virtual bool CanBeAttacked => true;

    protected virtual bool HasHurtResistance => true;

    public virtual void OnHurtAnimation() { }

    protected Entity? CurrentAttacker { get; private set; }

    public virtual bool OnInteract(Player by) => false;

    public bool AttackFrom(Vector3? source, int damage) => AttackFrom(source, damage, null);

    public bool AttackFrom(Vector3? source, int damage, Entity? attacker)
    {
        if (OnPunched(attacker))
            return true;

        CurrentAttacker = attacker;
        try
        {
            bool landed = ApplyAttack(source, damage);

            // Monster Hunter, for a player's melee or arrow kill (connected, Game matches the death animation instead)
            if (landed && !IsAlive && attacker is Player killer && this is not Player)
            {
                killer.Score++;
                if (IsMonster)
                {
                    Achievements.Trigger(killer, AchievementId.KillEnemy);
                }
            }

            if (landed && attacker != null && GameContext.Current.GetWorld is { } world)
            {
                if (attacker is Player owner)
                {
                    WolfAi.AlertOwnedWolves(world, owner, this);
                }
                if (this is Player victim)
                {
                    WolfAi.AlertOwnedWolves(world, victim, attacker);
                }
            }

            return landed;
        }
        finally
        {
            CurrentAttacker = null;
        }
    }

    private bool ApplyAttack(Vector3? source, int damage)
    {
        if (!IsAlive || !CanBeAttacked)
            return false;

        if (!HasHurtResistance)
        {
            TakeDamage(damage);
            return true;
        }

        if (mHurtResistTicks > MAX_HURT_RESIST_TICKS / 2)
        {
            // Still recovering: only the extra over the last hit lands, with no knockback
            if (damage <= mLastHurtAmount)
                return false;

            TakeDamage(damage - mLastHurtAmount);
            mLastHurtAmount = damage;
            return true;
        }

        mLastHurtAmount = damage;
        mHurtResistTicks = MAX_HURT_RESIST_TICKS;
        TakeDamage(damage);
        if (source.HasValue)
        {
            KnockBack(source.Value);
        }

        return true;
    }

    public virtual void KnockBack(Vector3 source)
    {
        const float PUSH = 0.4f * TickSystem.TPS;
        var away = new Vector3(Position.X - source.X, 0f, Position.Z - source.Z);
        if (away.LengthSquared() < 1e-4f)
            away = new Vector3(GameContext.Current.GameRandom.NextSingle() - .5f, 0f, GameContext.Current.GameRandom.NextSingle() - .5f);

        away = Vector3.Normalize(away);
        var v = Velocity / 2f + away * PUSH;
        v.Y = MathF.Min(Velocity.Y / 2f + PUSH, PUSH);
        Velocity = v;
    }

    public virtual void TakeDamage(int amount)
    {
        Health -= amount;
        CurrentAI?.OnHurt();

        mHitFlashTimer = HIT_FLASH_DURATION;

        if (Health <= 0)
            IsAlive = false;

        PlayMobSound(IsAlive ? HurtKind : "Die");
    }

    /// <summary>Mob sounds: a mob opts in by naming its folder; Resources/Audio/Entities/&lt;Folder&gt;/&lt;Folder&gt;&lt;Kind&gt;&lt;n&gt;.ogg</summary>
    protected virtual string? SoundFolder => null;
    protected virtual string IdleKind => "Idle";
    protected virtual string HurtKind => "Hurt";
    private float mIdleSoundTimer = float.NaN;
    private static readonly Dictionary<string, string[]> sSoundFiles = new();

    private static readonly string[] SoundKinds = ["Idle", "Hurt", "Die", "Hit", "Fireball", "Hop", "Bark", "Growl"];

    public const int SOUND_KIND_BITS = 4;

    protected void PlayMobSound(string kind)
    {
        int kindIndex = Array.IndexOf(SoundKinds, kind);
        if (SoundFolder == null || kindIndex < 0)
            return;

        // Clients can't match a server mob's id before its first tick
        if (!HasNetworkId && GameContext.Current.AudioManager is NullAudioManager)
            return;

        var cell = new Vector3i((int)MathF.Floor(mPos.X), (int)MathF.Floor(mPos.Y), (int)MathF.Floor(mPos.Z));
        GameContext.Current.PlayEffect(EffectId.MobSound, cell, (Id << SOUND_KIND_BITS) | kindIndex);
    }

    public virtual float SoundRange => 16f;

    public void PlayMobSoundFor(int kindIndex, Vector3 listener)
    {
        if (SoundFolder is not { } folder || kindIndex < 0 || kindIndex >= SoundKinds.Length)
            return;

        string kind = SoundKinds[kindIndex];
        if (!sSoundFiles.TryGetValue(folder + kind, out var files))
        {
            string dir = $"Resources/Audio/Entities/{folder}";
            files = Directory.Exists(dir) ? Directory.GetFiles(dir, $"{folder}{kind}*.ogg") : [];
            sSoundFiles[folder + kind] = files;
        }

        if (files.Length == 0)
            return;

        var source = mPos + new Vector3(0f, Height * 0.5f, 0f);
        float distance = Vector3.Distance(source, listener);
        if (distance > SoundRange)
            return;

        bool muffled = distance > 0.01f && GameContext.Current.GetWorld is { } world
            && world.RaycastBlocksOnly(listener, (source - listener) / distance, distance, solidOnly: true).Type == RaycastHitType.Block;

        var audio = GameContext.Current.AudioManager;
        var random = GameContext.Current.GameRandom;
        float range = muffled ? SoundRange * 0.5f : SoundRange;
        int volume = (int)(audio.SfxVol * Math.Clamp(1f - distance / range, 0f, 1f));
        if (volume > 0)
        {
            audio.PlayAudio(files[random.Next(files.Length)], volume, false, 0.8f + random.NextSingle() * 0.4f, source);
        }
    }

    private void TickIdleSound(float dt)
    {
        if (SoundFolder == null || !IsAlive)
            return;

        if (float.IsNaN(mIdleSoundTimer))
        {
            mIdleSoundTimer = NextIdleSoundGap();
            return;
        }

        mIdleSoundTimer -= dt;
        if (mIdleSoundTimer > 0f)
            return;

        PlayMobSound(IdleKind);
        mIdleSoundTimer = NextIdleSoundGap();
    }

    private static float NextIdleSoundGap() => 8f + GameContext.Current.GameRandom.NextSingle() * 12f;

    public virtual void Dispose() { }

    public int Proximity(float d, float maxDistance, int maxVolume) =>
        (int)(MathF.Pow(Math.Clamp(1f - d / maxDistance, 0f, 1f), 2f) * maxVolume);

    public float GetFlashIntensity()
    {
        return Math.Clamp(mHitFlashTimer / HIT_FLASH_DURATION, 0, 1);
    }

    public static void DisposeShader() => RenderBackend.Current.DisposeEntityShader();

    private const float GROUND_PROBE_DEPTH = 0.01f;

    public BlockType BlockUnderFeet(World world)
    {
        var box = GetBoundingBox();
        return world.GetBlock((int)MathF.Floor(mPos.X), (int)MathF.Floor(box.Min.Y - GROUND_PROBE_DEPTH), (int)MathF.Floor(mPos.Z));
    }

    public void SetWalkVelocity(float x, float y, float z)
    {
        if (IsOnGround && World != null)
        {
            var ground = BlockUnderFeet(World);
            float speed = BlockRegistry.GetWalkSpeedMultiplier(ground);
            x *= speed;
            z *= speed;
            float grip = MathF.Min(Physics.Grip(ground), 1f);
            x = mVel.X + (x - mVel.X) * grip;
            z = mVel.Z + (z - mVel.Z) * grip;
        }

        mVel = new Vector3(x, y, z);
    }

    public virtual Aabb GetBoundingBox()
    {
        float hw = Width / 2.0f;
        return new Aabb(new Vector3(mPos.X - hw, mPos.Y, mPos.Z - hw), new Vector3(mPos.X + hw, mPos.Y + Height, mPos.Z + hw));
    }

    public bool IsLookedAt(Vector3 origin, Vector3 dir, float maxDist, out float dist)
    {
        dist = float.MaxValue;
        if (!IsAlive)
            return false;

        Aabb box = GetBoundingBox();
        Vector3 invDir = new(
            dir.X != 0 ? 1f / dir.X : float.MaxValue,
            dir.Y != 0 ? 1f / dir.Y : float.MaxValue,
            dir.Z != 0 ? 1f / dir.Z : float.MaxValue);

        float t1 = (box.Min.X - origin.X) * invDir.X;
        float t2 = (box.Max.X - origin.X) * invDir.X;
        float t3 = (box.Min.Y - origin.Y) * invDir.Y;
        float t4 = (box.Max.Y - origin.Y) * invDir.Y;
        float t5 = (box.Min.Z - origin.Z) * invDir.Z;
        float t6 = (box.Max.Z - origin.Z) * invDir.Z;

        float tmin = MathF.Max(MathF.Max(MathF.Min(t1, t2), MathF.Min(t3, t4)), MathF.Min(t5, t6));
        float tmax = MathF.Min(MathF.Min(MathF.Max(t1, t2), MathF.Max(t3, t4)), MathF.Max(t5, t6));

        if (tmax < 0 || tmin > tmax)
            return false;

        dist = tmin >= 0 ? tmin : tmax;
        return dist <= maxDist;
    }

    private static int sNextServerId;

    public static int AllocateId() => Interlocked.Increment(ref sNextServerId);

    public void StartRiding(Entity vehicle)
    {
        if(vehicle.Rider != null)
            return;

        if (Vehicle != null)
            Vehicle.Rider = null;

        Vehicle = vehicle;
        vehicle.Rider = this;
    }

    public void Dismount()
    {
        if(Vehicle == null)
            return;
        Vehicle.Rider = null;
        
        
        Position = Vehicle.Position + new Vector3(1f, .5f, 0f);
        Vehicle = null;
    }

    internal static bool IsLostInFog(Vector3 point, float size) =>
        FogEnd < float.MaxValue && Vector3.Distance(point, CameraPosition) - size >= FogEnd;

    internal static float FogAmount(Vector3 point)
    {
        float d = Vector3.Distance(point, CameraPosition);
        if (FogEnd <= FogStart)
            return d >= FogEnd ? 1f : 0f;
        return Math.Clamp((d - FogStart) / (FogEnd - FogStart), 0f, 1f);
    }
}
