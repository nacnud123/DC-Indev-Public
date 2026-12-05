using DCI.BlockEntities;
using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks.Interaction;

namespace DCI.GameEntity;

public class MinecartEntity : Entity
{
    protected override bool InterpolatesItself => true;

    public enum CartKind : byte
    {
        Empty,
        Storage,
        Powered,
    }

    private const string CART_MODEL = "Resources/Entities/Minecart/Minecart.obj";
    private const string CART_TEXTURE = "Resources/Entities/Minecart/texture.png";
    private const string CHEST_CART_MODEL = "Resources/Entities/Chest Minecart/Chest Minecart.obj";
    private const string CHEST_CART_TEXTURE = "Resources/Entities/Chest Minecart/texture.png";
    private const string FURNACE_CART_MODEL = "Resources/Entities/Furnace Minecart/Furnace Minecart.obj";
    private const string FURNACE_CART_TEXTURE = "Resources/Entities/Furnace Minecart/texture.png";

    private const float GRAVITY_ACCEL = 3f;
    private const float BOOST_ACCEL = 4f;
    private const float MAX_SPEED = 8f;
    private const float DERAIL_SPEED = 0.05f;
    private const float PUSH_SPEED = 1f;

    private const float FRICTION_UNRIDDEN = 0.96f;
    private const float FRICTION_RIDDEN = 0.997f;
    private const float RIDDEN_STEP = 0.75f;

    private const float OFF_RAIL_GRAVITY = 16f;
    private const float OFF_RAIL_GROUND_DRAG = .5f;
    private const float OFF_RAIL_AIR_DRAG = .95f;
    private const float OFF_RAIL_TURN_DIST_SQ = .001f;
    private const float VOID_Y = -64f;
    
    private const float PLAYER_PUSH_REACH = 0.2f;
    private const float PLAYER_PUSH_SPEED = 1f;
    private const float RAIL_SAMPLE_DIST = 0.3f;

    private const int HIT_DAMAGE_SCALE = 10;
    private const int BREAK_DAMAGE = 40;
    private const int HIT_SHAKE_TICKS = 10;
    private const int PROXY_HIT_DAMAGE = 1;
    private const float SHAKE_DEGREES_SCALE = 0.1f;

    private int mHitDamage;
    private int mHitTicks;
    private int mRockDir = 1;

    private Vector3 mPrevPosition;
    private float mPrevYaw;
    private bool mIsOnRail;

    public CartKind Kind;

    /// <summary>Kind is read back by the save table, since the constructor needs it for the cargo</summary>
    public override void WriteSave(Saving.SavedEntity saved)
    {
        saved.CartKind = (byte)Kind;
        saved.Fuel = mFuel;
        if (Cargo == null)
            return;

        for (int i = 0; i < ChestData.CHEST_SLOTS; i++)
        {
            if (Cargo.GetSlot(i) is { } slot)
            {
                saved.Cargo.Add(new Saving.SerializableChestSlot()
                    { Index = i, Stack = Saving.SerializableStack.From(slot) });
            }
        }
    }

    public override void ReadSave(Saving.SavedEntity saved)
    {
        mFuel = saved.Fuel;
        if (Cargo == null)
            return;

        foreach (var slot in saved.Cargo)
        {
            Cargo.SetSlot(slot.Index, slot.Stack.ToItemStack());
        }
    }

    private readonly IRenderHandle? mChestModel;
    private readonly IRenderHandle? mFurnaceModel;
    public ChestData? Cargo;

    private int mFuel;
    private Vector3 mPushDir;
    private bool mIsPushFresh;
    private const int FUEL_PER_COAL = 3600;
    private const float POWERED_SPEED = 2.5f;

    private const float CART_PUSH = .1f * .5f * 20f;

    public Vector3i CargoKey => new(0, -1000 - Id, 0);

    public override bool IsPhysicallySolid => true;

    public override float Width => 0.98f;

    public override float Height => 0.7f;

    public override float Scale { get; set; } = 8f;

    public override Vector3 RiderOffset => new(0f, -0.5f, 0f);

    public int Fuel
    {
        get => mFuel;
        set => mFuel = value;
    }

    public MinecartEntity(Vector3 position)
    {
        Position = position;
        InitShader();
        Model = TryLoad(CART_MODEL, CART_TEXTURE);
        // Kind can be set after construction (MP client), so every variant is loaded up front; models are cached
        mChestModel = TryLoad(CHEST_CART_MODEL, CHEST_CART_TEXTURE);
        mFurnaceModel = TryLoad(FURNACE_CART_MODEL, FURNACE_CART_TEXTURE);
    }

    private static IRenderHandle? TryLoad(string model, string texture)
    {
        try
        {
            return RenderBackend.Current.LoadModel(model, texture);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Minecart] Failed to load {model}: {ex.Message}");
            return null;
        }
    }

    public MinecartEntity(Vector3 position, CartKind kind) : this(position)
    {
        Kind = kind;
        if (kind == CartKind.Storage)
            Cargo = new ChestData(CargoKey);
    }

    public override void Tick(World world)
    {
        if (!IsAlive)
            return;

        TickShake();

        mPrevPosition = Position;
        mPrevYaw = Yaw;

        CollideWithCarts(world);

        int bx = (int)MathF.Floor(Position.X), by = (int)MathF.Floor(Position.Y), bz = (int)MathF.Floor(Position.Z);
        var block = world.GetBlock(bx, by, bz);

        // After crossing onto or off a slope the rail can be a level up or down, since each tick overshoots slightly
        if (!BlockRail.IsRailBlock(block))
        {
            int stepBy = mIsOnRail && BlockRail.IsRailBlock(world.GetBlock(bx, by + 1, bz)) ? by + 1 :
                BlockRail.IsRailBlock(world.GetBlock(bx, by - 1, bz)) ? by - 1 : by;

            if (stepBy != by)
            {
                by = stepBy;
                // Move Position too, or the projection below extrapolates past the segment and derails the cart
                Position = new Vector3(Position.X, by, Position.Z);
                block = world.GetBlock(bx, by, bz);
            }
        }

        if (!BlockRail.IsRailBlock(block))
        {
            TickOffRail(world);
            return;
        }

        if (!mIsOnRail)
        {
            Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
            mIsOnRail = true;
        }

        int meta = world.GetMetadata(bx, by, bz);
        bool onPowered = block == BlockType.PoweredRail;
        int shape = BlockRail.IsStraightOnly(block) ? meta & 7 : meta;

        // Snap onto the rail's centerline, then carry the speed along it in whichever direction velocity already points
        var (localA, localB) = BlockRail.GetCenterline(shape);
        Vector3 cell = new(bx, by, bz);
        Vector3 a = localA + cell, b = localB + cell;
        Vector3 seg = b - a;
        float segLen = seg.Length();
        Vector3 dir = seg / segLen;

        float t = Vector3.Dot(Position - a, seg) / (segLen * segLen);
        Position = a + seg * t;

        // Speed comes from Velocity.Length() so kinks between segments don't bleed it; the dot only picks forward
        float speed = Velocity.Length();
        if (speed > 0f && Vector3.Dot(Velocity, dir) < 0f)
        {
            dir = -dir;
        }
        else if (speed == 0f && BlockRail.IsAscending(shape) && dir.Y > 0f)
        {
            dir = -dir;
        }

        Yaw = MathF.Atan2(dir.Z, dir.X);

        float dt = TickSystem.TICK_DURATION;

        if (BlockRail.IsAscending(shape))
        {
            bool headingUp = dir.Y > 0f;
            speed += (headingUp ? -GRAVITY_ACCEL : GRAVITY_ACCEL) * dt;
        }
        else if (onPowered && BlockPoweredRail.IsPowered(meta) && speed > 0f)
        {
            // Only boosts a cart already moving, so a freshly placed cart doesn't launch itself
            speed += BOOST_ACCEL * dt;
        }
        else if (onPowered)
        {
            speed = speed < DERAIL_SPEED * 2f ? 0f : speed * 0.5f;
        }

        if (Kind == CartKind.Powered && mFuel > 0)
        {
            mFuel--;

            if (mIsPushFresh || speed <= 0f)
            {
                if (Vector3.Dot(mPushDir, dir) < 0f)
                    dir = -dir;
                mIsPushFresh = false;
            }

            var flat = new Vector3(dir.X, 0f, dir.Z);
            if (flat.LengthSquared() > .0001f)
                mPushDir = Vector3.Normalize(flat);

            speed = MathF.Max(speed, POWERED_SPEED);

            if (mFuel % 20 == 0)
            {
                GameContext.Current.ParticleSystem?.SpawnSmokeParticle(Position - new Vector3(.5f, 0f, .5f));
            }
        }

        speed *= Rider != null ? FRICTION_RIDDEN : FRICTION_UNRIDDEN;
        // Raised cap for a ridden cart so its slower step can still reach MAX_SPEED
        speed = Math.Clamp(speed, 0f, Rider != null ? MAX_SPEED / RIDDEN_STEP : MAX_SPEED);
        if (speed < DERAIL_SPEED && !onPowered)
            speed = 0f;

        if (speed <= 0f)
        {
            Velocity = Vector3.Zero;
            FollowRider();
            return;
        }

        Vector3 step = dir * (speed * (Rider != null ? RIDDEN_STEP : 1f) * dt);
        if (TryStopAtRailEnd(world, a, b, dir, step))
        {
            Velocity = Vector3.Zero;
            FollowRider();
            return;
        }

        Position += step;
        Velocity = dir * speed;

        FollowRider();
    }

    private void TickOffRail(World world)
    {
        if (Position.Y < VOID_Y)
        {
            Break(world);
            return;
        }

        if (mIsOnRail)
        {
            LeaveRail();
        }

        float dt = TickSystem.TICK_DURATION;
        Vector3 velocity = Velocity;
        velocity.Y -= OFF_RAIL_GRAVITY * dt;
        velocity.X = Math.Clamp(velocity.X, -MAX_SPEED, MAX_SPEED);
        velocity.Z = Math.Clamp(velocity.Z, -MAX_SPEED, MAX_SPEED);

        if (IsOnGround)
        {
            velocity *= OFF_RAIL_GROUND_DRAG;
        }

        Vector3 wanted = velocity * dt;
        Vector3 actual = Physics.MoveWithCollision(world, GetBoundingBox(), wanted);
        Position += actual;

        if (actual.X != wanted.X) velocity.X = 0f;
        if (actual.Y != wanted.Y) velocity.Y = 0f;
        if (actual.Z != wanted.Z) velocity.Z = 0f;

        IsOnGround = Physics.IsOnGround(world, GetBoundingBox());
        if (!IsOnGround)
        {
            velocity *= OFF_RAIL_AIR_DRAG;
        }

        Velocity = velocity;

        if (actual.X * actual.X + actual.Z * actual.Z > OFF_RAIL_TURN_DIST_SQ)
        {
            Yaw = MathF.Atan2(actual.Z, actual.X);
        }

        FollowRider();
    }

    public void PushFrom(Player player)
    {
        if (Rider != null || IsRemoteProxy || !IsAlive)
            return;

        var reach = new Vector3(PLAYER_PUSH_REACH, 0f, PLAYER_PUSH_REACH);
        var box = GetBoundingBox();
        if (!new Aabb(box.Min - reach, box.Max + reach).Intersects(player.GetBoundingBox()))
            return;

        var away = new Vector3(Position.X - player.Position.X, 0f, Position.Z - player.Position.Z);
        float dist = away.Length();
        Vector3 dir = dist > .001f ? away / dist : Vector3.UnitX;
        Vector3 push = dir * (MathF.Min(1f / MathF.Max(dist, .001f), 1f) * PLAYER_PUSH_SPEED);

        if (mIsOnRail)
        {
            // Yaw holds the rail direction while on a rail
            var railDir = new Vector3(MathF.Cos(Yaw), 0f, MathF.Sin(Yaw));
            push = railDir * Vector3.Dot(push, railDir);
        }

        Velocity += push;
    }

    private void LeaveRail()
    {
        mIsOnRail = false;
        var flat = new Vector3(Velocity.X, 0f, Velocity.Z);
        Velocity = flat.LengthSquared() > .001f ? Vector3.Normalize(flat) * Velocity.Length() : Vector3.Zero;
    }

    private bool TryStopAtRailEnd(World world, Vector3 a, Vector3 b, Vector3 dir, Vector3 step)
    {
        Vector3 end = Vector3.Dot(b - a, dir) > 0f ? b : a;
        var flatDir = Vector3.Normalize(new Vector3(dir.X, 0f, dir.Z));
        int ex = (int)MathF.Floor(end.X + flatDir.X * .01f), ez = (int)MathF.Floor(end.Z + flatDir.Z * .01f);
        int ey = (int)MathF.Floor(end.Y);

        for (int y = ey - 1; y <= ey + 1; y++)
        {
            if (BlockRail.IsRailBlock(world.GetBlock(ex, y, ez)))
                return false;
        }

        var flat = new Vector3(step.X, 0f, step.Z);
        Vector3 moved = Physics.MoveWithCollision(world, GetBoundingBox(), flat);
        if ((flat - moved).LengthSquared() < 1e-8f)
            return false;

        Position += moved;
        return true;
    }


    /// <summary>Writes through Entity's Position setter, since Player's resets the camera interpolation on every write</summary>
    private void FollowRider()
    {
        if (Rider != null)
            Rider.Position = Position + RiderOffset;
    }

    public override void ApplyRiderInput(PlayerInput input)
    {
        if (!mIsOnRail || Velocity.LengthSquared() > 0.0001f)
            return;

        if (!input.IsMovingForward && !input.IsMovingBack)
            return;

        if (Rider is not Player p)
            return;

        // Only needs to roughly point the right way; Tick's projection onto the rail does the rest
        float camYaw = float.DegreesToRadians(p.Camera.Yaw);
        var dir = new Vector3(MathF.Cos(camYaw), 0f, MathF.Sin(camYaw));
        if (input.IsMovingBack)
            dir = -dir;

        Velocity = dir * PUSH_SPEED;
    }

    protected override bool HasHurtResistance => false;

    public override void KnockBack(Vector3 source) { }

    public override void TakeDamage(int amount)
    {
        Shake(amount);
        if (mHitDamage > BREAK_DAMAGE)
            Break(GameContext.Current.GetWorld);
    }

    public override void OnHurtAnimation()
    {
        if (IsRemoteProxy)
            Shake(PROXY_HIT_DAMAGE);
    }

    protected override void TickProxyAnimation() => TickShake();

    private void Shake(int amount)
    {
        mRockDir = -mRockDir;
        mHitTicks = HIT_SHAKE_TICKS;
        mHitDamage += Math.Max(amount, 0) * HIT_DAMAGE_SCALE;
    }

    private void TickShake()
    {
        if (mHitTicks > 0)
            mHitTicks--;
        if (mHitDamage > 0)
            mHitDamage--;
    }

    private float GetShakeRoll()
    {
        float pt = Math.Clamp(PartialTick, 0f, 1f);
        float ticks = mHitTicks - pt;
        float damage = MathF.Max(mHitDamage - pt, 0f);
        if (ticks <= 0f)
            return 0f;

        return float.DegreesToRadians(MathF.Sin(ticks) * ticks * damage * SHAKE_DEGREES_SCALE * mRockDir);
    }

    private void Break(World world)
    {
        Rider?.Dismount();
        Velocity = Vector3.Zero;
        var item = Kind switch
        {
            CartKind.Storage => ItemType.StorageMinecart,
            CartKind.Powered => ItemType.PoweredMinecart,
            _ => ItemType.Minecart,
        };
        world.AddEntity(new DroppedItemEntity(Position, ItemStack.FromItem(item)));

        if (Kind == CartKind.Storage)
        {
            Cargo?.DropContents(world);
            BlockEntityManager.Remove(CargoKey);
        }

        IsAlive = false;
    }

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        var model = Kind switch
        {
            CartKind.Storage => mChestModel ?? Model,
            CartKind.Powered => mFurnaceModel ?? Model,
            _ => Model,
        };
        if (model == null)
            return;

        // Proxies never run Tick, so their previous pose is stale; TickProxy already smooths them
        float t = IsRemoteProxy ? 1f : Math.Clamp(PartialTick, 0f, 1f);
        Vector3 pos = Vector3.Lerp(mPrevPosition, Position, t);
        float yaw = LerpAngle(mPrevYaw, Yaw, t);
        float pitch = 0f;

        // Samples the rail ahead and behind so the cart tilts smoothly onto and off slopes
        var world = GameContext.Current.GetWorld;
        if (SnapToRail(world, pos) is { } center)
        {
            var forward = new Vector3(MathF.Cos(yaw), 0f, MathF.Sin(yaw));
            Vector3 front = RailPointAlong(world, center, forward, RAIL_SAMPLE_DIST) ?? center;
            Vector3 back = RailPointAlong(world, center, forward, -RAIL_SAMPLE_DIST) ?? center;
            pos = new Vector3(center.X, (front.Y + back.Y) * .5f, center.Z);

            Vector3 d = front - back;
            float flat = MathF.Sqrt(d.X * d.X + d.Z * d.Z);
            if (flat > .0001f)
            {
                pitch = MathF.Atan2(d.Y, flat);
            }
        }

        // Yaw turns toward positive Z but CreateRotationY turns toward negative Z, so it is negated here
        Matrix4x4 mvp = Matrix4x4.CreateScale(Scale) * Matrix4x4.CreateRotationX(GetShakeRoll()) * Matrix4x4.CreateRotationZ(pitch) *
                        Matrix4x4.CreateRotationY(-yaw) * Matrix4x4.CreateTranslation(pos) * view * projection;
        DrawPart(model, mvp);
    }

    private static bool TryGetRail(World world, Vector3 p, out Vector3 a, out Vector3 b)
    {
        int bx = (int)MathF.Floor(p.X), by = (int)MathF.Floor(p.Y), bz = (int)MathF.Floor(p.Z);
        if (!BlockRail.IsRailBlock(world.GetBlock(bx, by, bz)))
        {
            by = BlockRail.IsRailBlock(world.GetBlock(bx, by - 1, bz)) ? by - 1 : by + 1;
        }

        var block = world.GetBlock(bx, by, bz);
        if (!BlockRail.IsRailBlock(block))
        {
            a = b = default;
            return false;
        }

        int meta = world.GetMetadata(bx, by, bz);
        var (localA, localB) = BlockRail.GetCenterline(BlockRail.IsStraightOnly(block) ? meta & 7 : meta);
        var cell = new Vector3(bx, by, bz);
        a = localA + cell;
        b = localB + cell;
        return true;
    }

    private static Vector3? SnapToRail(World world, Vector3 p)
    {
        if (!TryGetRail(world, p, out var a, out var b))
            return null;

        Vector3 seg = b - a;
        var flatSeg = new Vector3(seg.X, 0f, seg.Z);
        var flatOffset = new Vector3(p.X - a.X, 0f, p.Z - a.Z);
        float t = Math.Clamp(Vector3.Dot(flatOffset, flatSeg) / flatSeg.LengthSquared(), 0f, 1f);
        return a + seg * t;
    }

    private static Vector3? RailPointAlong(World world, Vector3 p, Vector3 forward, float dist)
    {
        if (!TryGetRail(world, p, out var a, out var b))
            return null;

        var flatDir = Vector3.Normalize(new Vector3(b.X - a.X, 0f, b.Z - a.Z));
        if (Vector3.Dot(flatDir, forward) < 0f)
        {
            flatDir = -flatDir;
        }

        return SnapToRail(world, p + flatDir * dist);
    }

    public bool TryFuel(Entity by)
    {
        if (Kind != CartKind.Powered)
            return false;

        mFuel += FUEL_PER_COAL;
        var away = Position - by.Position;
        away.Y = 0f;
        mPushDir = away.LengthSquared() > .0001f ? Vector3.Normalize(away) : Vector3.UnitX;
        mIsPushFresh = true;
        return true;
    }

    private void CollideWithCarts(World world)
    {
        var box = GetBoundingBox();
        var grown = new Aabb(box.Min - new Vector3(0.2f, 0f, 0.2f), box.Max + new Vector3(0.2f, 0f, 0.2f));

        foreach (var e in world.Entities)
        {
            if (e == this || e is not MinecartEntity other || !other.IsAlive || other.IsRemoteProxy)
                continue;

            if (grown.Intersects(other.GetBoundingBox()))
            {
                other.CollideWith(this);
            }
        }
    }

    private void CollideWith(MinecartEntity cart)
    {
        var d = new Vector3(cart.Position.X - Position.X, 0f, cart.Position.Z - Position.Z);
        float dist = d.Length();
        if (dist < 0.01f)
            return;

        var facing = new Vector3(MathF.Cos(Yaw), 0f, MathF.Sin(Yaw));
        if (MathF.Abs(Vector3.Dot(d / dist, facing)) < 0.8f)
            return;

        Vector3 push = d / dist * MathF.Min(1f / dist, 1f) * CART_PUSH;
        bool mePowered = Kind == CartKind.Powered, cartPowered = cart.Kind == CartKind.Powered;

        if (cartPowered && !mePowered)
        {
            Velocity = Velocity * .2f + cart.Velocity - push;
            cart.Velocity *= .95f;
        }
        else if (mePowered && !cartPowered)
        {
            cart.Velocity = cart.Velocity * .2f + Velocity + push;
            Velocity *= .95f;
        }
        else
        {
            Vector3 half = (Velocity + cart.Velocity) * .5f;
            Velocity = Velocity * .2f + half - push;
            cart.Velocity = cart.Velocity * .2f + half + push;
        }
    }
}