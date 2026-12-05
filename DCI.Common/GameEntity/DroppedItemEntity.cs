using DCI.Core;
using DCI.Items;
using DCI.Net;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.GameEntity;

/// <summary>An item/block stack dropped in the world; ticks arcade physics and is picked up by the player.</summary>
public class DroppedItemEntity : Entity
{
    public override bool IsTargetable => false;
    public override float ShadowSize => 0.2f;

    private const float ITEM_GRAVITY = 8f;
    private const float TERMINAL_VEL = 20f;
    private const float DRAG = 0.98f;
    private const float GROUND_FRICTION = 0.7f;
    private const float BOUNCE = 0.4f;
    private const float PUSH_OUT_MIN = 0.1f * TickSystem.TPS, PUSH_OUT_RANGE = 0.2f * TickSystem.TPS;
    private const int MAX_AGE = 6000;
    public const int PICKUP_DELAY = 10;
    public const int THROWN_PICKUP_DELAY = 40;
    private const float SPIN_SPEED = 1.2f;
    private const float SPRITE_SIZE = 0.5f;
    private const float SPLASH_RESET_CLEARANCE = 0.5f;

    private const int LAVA_FIRE_TICKS = 600;
    private const int CONTACT_FIRE_TICKS = 300;

    private const int VERTEX_STRIDE = 8;

    private ItemStack mStack;

    private const int COLLECT_TICKS = 3;
    public Entity? CollectedBy { get; private set; }
    private int mCollectTicks;
    private Vector3 mCollectFrom;

    public ItemStack Stack
    {
        get => mStack;
        internal set => mStack = value;
    }

    private readonly bool mIsCubeBlock;
    private readonly IRenderHandle? mRenderAtlas;
    private IRenderHandle? mMesh;
    private int mVertexCount;

    private float mSpinAngle;
    private float mRenderSpin;
    private readonly float mBobPhase;
    private int mAge;
    private int mFireTicks;
    private bool mWasInWater;
    public int PickupDelay { get; set; } = PICKUP_DELAY;


    public static void SpawnEach(World world, Vector3 position, ItemStack stack, float spread = 0f)
    {
        var rng = GameContext.Current.GameRandom;
        for (int i = 0; i < stack.Count; i++)
        {
            var offset = new Vector3(rng.NextSingle() - .5f, rng.NextSingle() - .5f, rng.NextSingle() - .5f) * spread;
            world.AddEntity(new DroppedItemEntity(position + offset, stack.WithCount(1)));
        }
    }

    public DroppedItemEntity(Vector3 position, ItemStack stack)
    {
        Position = position;
        mStack = stack;
        Width = 0.25f;
        Height = 0.25f;

        var rng = GameContext.Current.GameRandom;
        Velocity = new Vector3(
            (float)(rng.NextDouble() - 0.5) * 1.0f,
            3.0f,
            (float)(rng.NextDouble() - 0.5) * 1.0f
        );

        mBobPhase = (float)(rng.NextDouble() * MathF.PI * 2f);

        if (stack.IsBlock)
        {
            mIsCubeBlock = ItemMesh.IsCube(stack);
        }

        var backend = RenderBackend.Current;
        bool useItemAtlas = !stack.IsBlock || BlockRegistry.Get(stack.Block).UsesItemAtlas;
        mRenderAtlas = useItemAtlas ? backend.ItemAtlas : backend.WorldAtlas;

        this.Health = 5;

        UploadMesh(ItemMesh.Build(stack));
    }

    /// <summary>Server has no GPU: CreateMesh just returns a null handle there, so this stays safe headless</summary>
    private void UploadMesh(float[] arr)
    {
        mVertexCount = arr.Length / ItemMesh.VERTEX_STRIDE;
        mMesh = RenderBackend.Current.CreateMesh(arr, mVertexCount);
    }

    protected override void TickProxyAnimation() => mAge++;

    /// <summary>The stack is read back by the save table, since the constructor needs it</summary>
    public override void WriteSave(Saving.SavedEntity saved) => saved.Stack = Saving.SerializableStack.From(mStack);

    private static bool IsFullCube(World world, int x, int y, int z)
    {
        var b = world.GetBlock(x, y, z);
        return BlockRegistry.IsSolid(b) && BlockRegistry.GetBoundsMin(b) == Vector3.Zero &&
               BlockRegistry.GetBoundsMax(b) == Vector3.One;
    }

    /// <summary>With its middle inside a full cube, it heads for the nearest open face (often straight up)</summary>
    private bool PushOutOfBlocks(World world)
    {
        var mid = Position + new Vector3(0f, Height * 0.5f, 0f);
        int x = (int)MathF.Floor(mid.X), y = (int)MathF.Floor(mid.Y), z = (int)MathF.Floor(mid.Z);
        if (!IsFullCube(world, x, y, z))
            return false;

        float fx = mid.X - x, fy = mid.Y - y, fz = mid.Z - z;
        int dir = -1;
        float best = float.MaxValue;

        void Consider(bool open, float distance, int which)
        {
            if (open && distance < best)
            {
                best = distance;
                dir = which;
            }
        }

        Consider(!IsFullCube(world, x - 1, y, z), fx, 0);
        Consider(!IsFullCube(world, x + 1, y, z), 1f - fx, 1);
        Consider(!IsFullCube(world, x, y - 1, z), fy, 2);
        Consider(!IsFullCube(world, x, y + 1, z), 1f - fy, 3);
        Consider(!IsFullCube(world, x, y, z - 1), fz, 4);
        Consider(!IsFullCube(world, x, y, z + 1), 1f - fz, 5);

        if (dir < 0)
        {
            Velocity = Vector3.Zero;
            return true;
        }

        float push = PUSH_OUT_MIN + GameContext.Current.GameRandom.NextSingle() * PUSH_OUT_RANGE;
        var v = Velocity;

        // A sideways push holds its height, since nothing stops it falling into the block below while it ignores collision
        if (dir is 0 or 1 or 4 or 5)
            v.Y = 0f;

        switch (dir)
        {
            case 0: v.X = -push; break;
            case 1: v.X = push; break;
            case 2: v.Y = -push; break;
            case 3: v.Y = push; break;
            case 4: v.Z = -push; break;
            case 5: v.Z = push; break;
        }

        Velocity = v;
        return true;
    }

    public override void Tick(World world)
    {
        float dt = TickSystem.TICK_DURATION;

        if (CollectedBy != null)
        {
            var target = CollectedBy.Position + new Vector3(0f, CollectedBy.EyeHeight - .5f, 0f);
            Position = Vector3.Lerp(mCollectFrom, target, ++mCollectTicks / (float)COLLECT_TICKS);
            if (mCollectTicks >= COLLECT_TICKS)
                IsAlive = false;

            return;
        }

        if (PickupDelay > 0)
            PickupDelay--;

        if (++mAge >= MAX_AGE)
        {
            IsAlive = false;
            return;
        }

        int bx = (int)MathF.Floor(Position.X);
        int by = (int)MathF.Floor(Position.Y + Height * 0.5f);
        int bz = (int)MathF.Floor(Position.Z);
        var centreBlock = world.GetBlock(bx, by, bz);
        bool inLava = centreBlock == BlockType.Lava;
        bool wet = centreBlock == BlockType.Water;

        if (wet && !mWasInWater)
            GameContext.Current.PlayEffect(EffectId.Splash, new Vector3i(bx, by, bz), 0);

        // Keep the entry latched while buoyancy bobs the item just above the water.
        if (wet)
            mWasInWater = true;
        else if (world.GetBlock(bx, (int)MathF.Floor(Position.Y + Height * 0.5f - SPLASH_RESET_CLEARANCE), bz) != BlockType.Water)
            mWasInWater = false;

        if (wet)
        {
            mFireTicks = 0;
        }
        else if (mFireTicks > 0)
        {
            if (mFireTicks % 20 == 0)
            {
                TakeDamage(1);
            }

            mFireTicks--;
        }

        if (inLava)
        {
            TakeDamage(4);
            mFireTicks = LAVA_FIRE_TICKS;
            GameContext.Current?.PlayEffect(EffectId.ItemFizz, new Vector3i(bx, by, bz), 0);
        }

        if (!IsAlive)
            return;

        mSpinAngle += SPIN_SPEED * dt;

        var velocity = Velocity;
        bool inFluid = ApplyFluidForces(world, Position, ref velocity);

        if (!inFluid)
        {
            velocity.Y -= ITEM_GRAVITY * dt;
            if (velocity.Y < -TERMINAL_VEL)
                velocity.Y = -TERMINAL_VEL;
        }

        Velocity = velocity;

        if (inLava)
        {
            var rng = GameContext.Current.GameRandom;
            Velocity = new Vector3((rng.NextSingle() - rng.NextSingle()) * 4f, 4f,
                (rng.NextSingle() - rng.NextSingle()) * 4f);
        }

        // Inside a block, collision would pin it, so it glides out unhindered
        bool buried = PushOutOfBlocks(world);

        Vector3 frameVel = Velocity * dt;
        Vector3 actual = buried ? frameVel : Physics.MoveWithCollision(world, GetBoundingBox(), frameVel);
        Position += actual;

        bool hitY = MathF.Abs(actual.Y) < MathF.Abs(frameVel.Y) * 0.99f;
        if (hitY)
        {
            if (Velocity.Y < 0)
            {
                IsOnGround = true;
                float bounce = -Velocity.Y * BOUNCE;
                Velocity = new Vector3(Velocity.X, bounce < 0.5f ? 0f : bounce, Velocity.Z);
            }
            else
            {
                Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
            }
        }
        else
        {
            IsOnGround = Physics.IsOnGround(world, GetBoundingBox());
        }

        if (TouchesFireOrLava(world))
        {
            TakeDamage(1);
            if (!wet)
                mFireTicks = mFireTicks > 0 ? mFireTicks + 1 : CONTACT_FIRE_TICKS;

            if (!IsAlive)
                return;
        }

        FireTimer = mFireTicks * dt;

        // Skipped in fluid: the fluid's own heavier drag already applied above, stacking would stall the drop
        if (!inFluid)
        {
            Velocity *= DRAG;

            if (IsOnGround)
            {
                float friction = 1f - (1f - GROUND_FRICTION) * Physics.Grip(BlockUnderFeet(world));
                Velocity = new Vector3(Velocity.X * friction, Velocity.Y, Velocity.Z * friction);
            }
        }

        if (PickupDelay == 0)
        {
            // Singleplayer only: a server has no "the" player, GetPlayer is null there and it owns pickup itself
            var player = GameContext.Current.GetPlayer;
            var inv = GameContext.Current.PlayerInventory;

            if (player != null && inv != null && InPickupRange(player))
            {
                var leftover = inv.AddGetRemainder(mStack);

                if (leftover is not { } rest || rest.Count < mStack.Count)
                {
                    GameContext.Current.AudioManager.PlayPickupSound();
                    PickupNotifier.Raise(mStack.WithCount(mStack.Count - (leftover?.Count ?? 0)));
                }

                if (leftover is { } remainder)
                {
                    mStack = remainder;
                }
                else
                {
                    StartCollect(player);
                }
            }
        }
    }

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        // mBobPhase randomizes each drop's phase so a pile of items doesn't bob in unison
        // Age and spin only advance on ticks, so the partial tick carries them between; a collected item has stopped both
        float partial = CollectedBy == null ? Math.Clamp(PartialTick, 0f, 1f) : 0f;
        float bob = MathF.Sin((mAge + partial) / 10.0f + mBobPhase) * 0.1f + 0.1f;
        mRenderSpin = mSpinAngle + (IsRemoteProxy ? 0f : SPIN_SPEED * TickSystem.TICK_DURATION * partial);

        // Greyscale block art and tinted items get their colour here; reset so the fire overlay isn't tinted
        RenderBackend.Current.SetVector3("uTint", Stack.IconTint);

        if (mIsCubeBlock)
        {
            DrawCube(view, projection, bob);
        }
        else
        {
            DrawBillboard(view, projection, bob);
        }

        RenderBackend.Current.SetVector3("uTint", Vector3.One);
    }

    private void DrawCube(Matrix4x4 view, Matrix4x4 projection, float bob)
    {
        Matrix4x4 mvp =
            Matrix4x4.CreateTranslation(-0.5f, 0f, -0.5f)
            * Matrix4x4.CreateScale(0.25f)
            * Matrix4x4.CreateRotationY(mRenderSpin)
            * Matrix4x4.CreateTranslation(Position + new Vector3(0f, bob, 0f))
            * view
            * projection;

        if (mMesh != null)
        {
            RenderBackend.Current.DrawMesh(mMesh, mRenderAtlas, mvp);
        }
    }

    private void DrawBillboard(Matrix4x4 view, Matrix4x4 projection, float bob)
    {
        var viewer = GameContext.Current.GetPlayer;
        float dx = viewer.Camera.Position.X - Position.X;
        float dz = viewer.Camera.Position.Z - Position.Z;

        // The sprite spans x 0 to 1, so centre it before turning
        Matrix4x4 mvp =
            Matrix4x4.CreateTranslation(-0.5f, 0f, 0f)
            * Matrix4x4.CreateScale(SPRITE_SIZE)
            * Matrix4x4.CreateRotationY(MathF.Atan2(dx, dz))
            * Matrix4x4.CreateTranslation(Position + new Vector3(0f, bob, 0f))
            * view
            * projection;

        if (mMesh != null)
        {
            RenderBackend.Current.DrawMesh(mMesh, mRenderAtlas, mvp);
        }
    }

    public void StartCollect(Entity collector)
    {
        CollectedBy = collector;
        mCollectFrom = Position;
        IsRemoteProxy = false;
    }

    public bool InPickupRange(Entity player)
    {
        var reach = player.GetBoundingBox();
        reach.Min -= new Vector3(1f, 0f, 1f);
        reach.Max += new Vector3(1f, 0f, 1f);
        return reach.Intersects(GetBoundingBox());
    }

    public override void TakeDamage(int amount)
    {
        Health -= amount;
        if (Health <= 0)
            IsAlive = false;
    }

    /// <summary>Shrunk slightly so only overlapped cells count, not touching ones</summary>
    private bool TouchesFireOrLava(World world)
    {
        var box = GetBoundingBox();
        int minX = (int)MathF.Floor(box.Min.X + 0.001f), maxX = (int)MathF.Floor(box.Max.X - 0.001f);
        int minY = (int)MathF.Floor(box.Min.Y + 0.001f), maxY = (int)MathF.Floor(box.Max.Y - 0.001f);
        int minZ = (int)MathF.Floor(box.Min.Z + 0.001f), maxZ = (int)MathF.Floor(box.Max.Z - 0.001f);

        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    if (world.GetBlock(x, y, z) is BlockType.Fire or BlockType.Lava)
                        return true;
                }
            }
        }

        return false;
    }


    public override void Dispose()
    {
        mMesh?.Dispose();
        mMesh = null;
    }
}