using DCI.Core;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.GameEntity;

/// <summary>The player: movement here, interaction in Player.Interaction.cs; physics at 20Hz, camera per frame in UpdateVisual</summary>
public partial class Player : Entity
{
    protected override bool InterpolatesItself => true;

    public PlayerInput Input;

    public Action<Entity>? OnDismounted;

    public BobberEntity? ActiveBobber { get; set; }

    private const float GRAVITY_PER_TICK = 0.08f;
    private const float VERTICAL_DRAG = 0.98f;
    private const float JUMP_MOTION = 0.42f;
    private const float AIR_FRICTION = 0.91f;
    private const float GROUND_ACCEL = 0.1f;
    private const float AIR_ACCEL = 0.02f;
    private const float FLUID_ACCEL = 0.02f;

    /// <summary>0.546 cubed (ground friction 0.6 * 0.91); dividing acceleration by it keeps top speed the same on every surface</summary>
    private const float ACCEL_FRICTION_NORM = 0.16277136f;

    private const float WATER_DRAG = 0.8f;
    private const float LAVA_DRAG = 0.5f;
    private const float FLUID_GRAVITY = 0.02f;
    private const float FLUID_SWIM_MOTION = 0.04f;
    private const float FLUID_LEDGE_HOP = 0.3f;

    private const float SNEAK_INPUT_SCALE = 0.3f;
    private const float SLOWED_JUMP_MOTION = 0.15f;

    private const float SPRINT_ACCEL_MULT = 1.3f;
    private const float SPRINT_JUMP_KICK = 0.2f;

    private const float FLY_SPEED = 10.0f;
    private const float FLY_SPRINT_MULTIPLIER = 10f;

    public Camera Camera { get; }
    public bool IsFlying { get; private set; }
    public bool IsSprinting { get; private set; }
    public bool IsSneaking { get; private set; }
    protected override bool CanBeAttacked => !GameContext.Current.IsCreative;

    public bool IsUnderWater { get; private set; }
    public bool IsInWater { get; private set; }
    public bool IsUnderLava { get; private set; }
    public bool IsInLava { get; private set; }
    private bool IsSlowedDown { get; set; }
    private bool mWasInWater = false;
    private bool mWasInLava = false;

    public float HorizontalSpeed { get; private set; }

    private const float SNEAK_EYE_DROP = 0.08f;
    public override float EyeHeight => IsSleeping ? SLEEP_EYE_HEIGHT : IsSneaking ? 1.62f - SNEAK_EYE_DROP : 1.62f;

    private float mWalkDistance;
    private float mPrevWalkDistance;
    private int mNextStepDistance = 1;

    private Vector3 mSpawnPosition;
    public Vector3 WorldSpawn => mSpawnPosition;
    private BlockType mSelectedBlock = BlockType.Grass;

    private byte mSelectedMetadata;

    private Vector3 mPrevPosition;

    private const float STEP_SMOOTH_SPEED = 24f;
    private float mStepSmoothOffset;

    private float mJumpTakeoffY;
    private float mJumpPeakY;
    private bool mIsTrackingJump;

    public string Name = "";

    public bool ServerOwnsHealth;

    public Action<int>? DamageHandler;

    /// <summary>Set on a server's proxy: the connected client owns this player's motion, so knockback is sent to it instead</summary>
    public Action<Vector3>? KnockBackHandler;

    public override void KnockBack(Vector3 source)
    {
        if (KnockBackHandler != null)
        {
            KnockBackHandler(source);
        }
        else
        {
            base.KnockBack(source);
        }
    }

    private float mInvincibilityTimer = 0f;
    const float INVINCIBILITY_TIMER = .5f;
    private int mDamageRemainder;
    public const int BASE_MAX_HEALTH = 20;
    public int MaxHealth { get; set; } = BASE_MAX_HEALTH;
    public int MaxMana { get; set; } = 20;


    private float mLavaDamageTimer = 0f;
    private float mFireDamageTimer = 0f;

    public const float BREATH_MAX = 15f;
    private float mBreathTimer = 0f;
    private float mDrownTimer = 0f;

    public float BreathFraction => mBreathTimer / BREATH_MAX;

    /// <summary>Setting Position also moves the camera and resets interpolation, so teleports arrive instead of sliding</summary>
    public new Vector3 Position
    {
        get => base.Position;
        set
        {
            base.Position = value;
            mPrevPosition = value;
            mStepSmoothOffset = 0f;
            Camera.Position = new Vector3(value.X, value.Y + EyeHeight, value.Z);
        }
    }

    public Vector3i SpawnPoint = new();

    public int Score;

    public void Revive()
    {
        IsAlive = true;
        Health = MaxHealth;
        FireTimer = 0f;
        mBreathTimer = BREATH_MAX;
        mInvincibilityTimer = 2f;
        Score = 0;
        ClearStuckArrows();
        ClearSleep();
    }

    public Player(Vector3 spawnPosition, float aspectRatio)
    {
        this.Health = 20;
        mSpawnPosition = spawnPosition;
        base.Position = spawnPosition;
        mPrevPosition = spawnPosition;
        Camera = new Camera(spawnPosition + new Vector3(0, 1.62f, 0), aspectRatio);
        IsSlowedDown = false;

        mBreathTimer = BREATH_MAX;
        mInvincibilityTimer = 2f;
    }
    

    /// <summary>One 20Hz simulation step: environment state, movement or sleep, periodic environmental damage timers</summary>
    public override void Tick(World world)
    {
        const float dt = TickSystem.TICK_DURATION;

        mPrevPosition = base.Position;
        mPrevWalkDistance = mWalkDistance;

        HandleInput();
        UpdateUnderwaterState(world);

        if (IsInWater && !mWasInWater)
        {
            GameContext.Current.ParticleSystem.SpawnWaterEntrySplash(base.Position, Width,
                MathF.Floor(base.Position.Y) + 1f);

            GameContext.Current.AudioManager.PlayBlockContactSound(BlockBreakMaterial.Water);
        }

        if (IsInLava && !mWasInLava)
        {
            GameContext.Current.ParticleSystem.SpawnBlockBreakParticles(
                new Vector3i((int)MathF.Floor(base.Position.X), (int)MathF.Floor(base.Position.Y + 1),
                    (int)MathF.Floor(base.Position.Z)),
                BlockType.Lava
            );
        }

        mWasInWater = IsInWater;
        mWasInLava = IsInLava;

        TickPeacefulHeal();

        if (!ServerOwnsHealth)
        {
            TickStuckArrows();
        }

        if (IsSleeping)
        {
            TickSleeping(world);
            return;
        }

        if (Vehicle != null)
        {
            // A riding player follows its vehicle, since Player overrides Tick without calling base
            Position = Vehicle.Position + Vehicle.RiderOffset;
            Velocity = Vector3.Zero;
            Vehicle.ApplyRiderInput(Input);
            return;
        }
        
        if (IsFlying)
        {
            TickFlying(world);
        }
        else if (IsInWater)
        {
            TickFluid(world, WATER_DRAG);
        }
        else if (IsInLava)
        {
            TickFluid(world, LAVA_DRAG);
        }
        else
        {
            TickWalking(world);
        }

        ResolveEntityCollisions(world);

        if (mInvincibilityTimer > 0)
            mInvincibilityTimer -= dt;

        if (IsInLava)
        {
            mLavaDamageTimer -= dt;
            if (mLavaDamageTimer <= 0)
            {
                TakeDamage(2);
                mLavaDamageTimer = .5f;
            }

            FireTimer = 15f;
        }
        else
        {
            mLavaDamageTimer = 0f;
        }

        var footX = (int)MathF.Floor(base.Position.X);
        var footY = (int)MathF.Floor(base.Position.Y);
        var footZ = (int)MathF.Floor(base.Position.Z);
        if (world.GetBlock(footX, footY, footZ) == BlockType.Fire)
            FireTimer = MathF.Max(FireTimer, 8f);

        if (IsInWater && FireTimer > 0f)
            FireTimer = 0f;

        if (FireTimer > 0f)
        {
            FireTimer -= dt;
            mFireDamageTimer -= dt;
            if (mFireDamageTimer <= 0f)
            {
                TakeDamage(1);
                mFireDamageTimer = 1f;
            }
        }
        else
        {
            mFireDamageTimer = 0f;
        }

        if (IsUnderWater)
        {
            mBreathTimer -= dt;
            if (mBreathTimer <= 0)
            {
                mDrownTimer -= dt;
                if (mDrownTimer <= 0)
                {
                    GameContext.Current.ParticleSystem?.SpawnBubbles(Camera.Position, 8);
                    TakeDamage(2);
                    mDrownTimer = 1f;
                }
            }
        }
        else
        {
            mBreathTimer = Math.Min(BREATH_MAX, mBreathTimer + dt * 2f);
            mDrownTimer = 1f;
        }
    }

    public void UpdateVisual(float deltaTime, float partialTick)
    {
        Vector3 eye = Vector3.Lerp(mPrevPosition, base.Position, Math.Clamp(partialTick, 0f, 1f));

        if (mStepSmoothOffset != 0f)
        {
            float decay = MathF.Min(1f, STEP_SMOOTH_SPEED * deltaTime);
            mStepSmoothOffset -= mStepSmoothOffset * decay;
            if (MathF.Abs(mStepSmoothOffset) < 0.001f)
                mStepSmoothOffset = 0f;
        }

        Camera.Position = new Vector3(eye.X, eye.Y + EyeHeight - mStepSmoothOffset, eye.Z);

        // Bob is driven by distance walked rather than time, so it stays locked to the footsteps
        float walk = mPrevWalkDistance + (mWalkDistance - mPrevWalkDistance) * Math.Clamp(partialTick, 0f, 1f);
        Camera.UpdateBob(walk, HorizontalSpeed, IsOnGround && !IsFlying, deltaTime);
        Camera.UpdateFov(IsSprinting && Input.HasMovement && !IsFlying, deltaTime);
        Camera.UpdateShake(deltaTime);
        float portalT = Math.Clamp(partialTick, 0f, 1f);
        Camera.UpdatePortalWobble(PortalTimeAt(portalT), PortalSpinDegrees(portalT));

        UpdateBodyAnimation(deltaTime);
    }

    /// <summary>Updates the in and under fluid flags and IsSlowedDown; must run before movement picks its mode</summary>
    public void UpdateUnderwaterState(World world)
    {
        var footX = (int)Math.Floor(base.Position.X);
        var footY = (int)Math.Floor(base.Position.Y);
        var footZ = (int)Math.Floor(base.Position.Z);

        // In a fluid means below its actual surface, so a shallow film is walked through, not swum in
        IsInWater = BlockFluid.ContainsPoint(world, BlockType.Water, base.Position);
        IsInLava = BlockFluid.ContainsPoint(world, BlockType.Lava, base.Position);

        // Eye position from the simulated position, so drowning doesn't depend on the render clock
        var eye = base.Position with { Y = base.Position.Y + EyeHeight };

        IsUnderWater = BlockFluid.ContainsPoint(world, BlockType.Water, eye);
        IsUnderLava = BlockFluid.ContainsPoint(world, BlockType.Lava, eye);

        IsSlowedDown = false;
        int eyeBlockY = (int)MathF.Floor(eye.Y);
        for (int y = footY; y <= eyeBlockY; y++)
        {
            if (BlockRegistry.GetSlowsEntity(world.GetBlock(footX, y, footZ)))
            {
                IsSlowedDown = true;
                break;
            }
        }
    }

    public void HandleMouseLook(Vector2 delta) => Camera.Rotate(delta.X, delta.Y);

    public Vector3? BedRespawnPosition(World overworld)
    {
        var bed = SpawnPoint;
        if (bed == default
            || overworld.GetBlock(bed.X, bed.Y - 1, bed.Z) != BlockType.Bed
            || overworld.GetBlock(bed.X, bed.Y, bed.Z) != BlockType.Air
            || overworld.GetBlock(bed.X, bed.Y + 1, bed.Z) != BlockType.Air)
            return null;

        return new Vector3(bed.X + 0.5f, bed.Y, bed.Z + 0.5f);
    }

    public void ResetPosition(Vector3? at = null)
    {
        ClearSleep();
        Position = at ?? mSpawnPosition; // the Player.Position setter also collapses render interpolation
        Velocity = Vector3.Zero;
        IsOnGround = false;
        mFallDistance = 0f;
        mWalkDistance = 0f;
        mNextStepDistance = 1;
        Camera.SetRotation(0, -90);
    }

    protected override bool TakesFallDamage => true;

    protected override void Fall(World world, float dist)
    {
        if (dist < 1f)
            return;

        var bx = (int)MathF.Floor(base.Position.X);
        var by = (int)MathF.Floor(base.Position.Y - 0.2f);
        var bz = (int)MathF.Floor(base.Position.Z);
        var mat = BlockRegistry.GetBlockBreakMaterial(world.GetBlock(bx, by, bz));
        GameContext.Current.AudioManager.PlayLandingSound(mat);

        base.Fall(world, dist);
    }

    /// <summary>Respects creative and invincibility frames, applies armour, and wakes a sleeper</summary>
    public override void TakeDamage(int amount)
    {
        // On a server health arrives by UpdateHealth, so it isn't computed here too
        if (ServerOwnsHealth)
            return;

        if (DamageHandler != null)
        {
            DamageHandler(amount);
            return;
        }

        if (GameContext.Current.IsCreative)
            return;

        if (mInvincibilityTimer > 0)
            return;


        var inv = GameContext.Current.PlayerInventory;
        if (inv != null)
        {
            amount = ApplyArmor(inv, amount);
            if (amount == 0)
            {
                // Armour absorbed the whole hit: still grant invincibility frames, but no damage or effects
                mInvincibilityTimer = INVINCIBILITY_TIMER;
                return;
            }
        }

        Health = Math.Max(0, Health - amount);
        mInvincibilityTimer = INVINCIBILITY_TIMER;
        Camera.Shake(0.5f);

        if (GameContext.Current.GetWorld is { } world)
        {
            WakeUp(world);
        }

        GameContext.Current.AudioManager.PlayPlayerHurtSound();
    }

    private int mPeacefulHealTicks;

    /// <summary>Peaceful heals half a heart every 20 ticks; on a server DCIServer does it, since it owns health there</summary>
    private void TickPeacefulHeal()
    {
        if (ServerOwnsHealth || DamageHandler != null || GameContext.Current.Difficulty != Difficulty.Peaceful)
            return;

        if (++mPeacefulHealTicks < TickSystem.TPS)
            return;

        mPeacefulHealTicks = 0;
        if (Health > 0 && Health < MaxHealth)
        {
            Heal(1);
        }
    }

    /// <summary>Armour scales the hit (remainder carried, so small hits add up) and wears; shared with the server.</summary>
    public int ApplyArmor(PlayerInventory inventory, int amount)
    {
        int scaled = amount * (25 - inventory.GetArmorValue()) + mDamageRemainder;
        mDamageRemainder = scaled % 25;
        inventory.DamageArmor(amount);
        return scaled / 25;
    }

    public void Heal(int amount)
    {
        this.Health = Math.Min(MaxHealth, Health + amount);
    }
}
