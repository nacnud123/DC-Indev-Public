using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.GameEntity;

public class BoatEntity : Entity
{
    protected override bool InterpolatesItself => true;

    private const string BOAT_MODEL = "Resources/Entities/Boat/Boat.obj";
    private const string BOAT_TEXTURE = "Resources/Entities/Boat/texture.png";

    /// <summary>Buoyancy is a spring: the deeper the origin is below the surface, the harder it's pushed up; it settles at the waterline</summary>
    private const float BUOYANCY_SPRING = 400f;
    private const float BUOYANCY_MAX_ACCEL = 100f;
    private const float VERTICAL_DAMPING = 16f;

    private const float VISUAL_LIFT = 0.15f;

    private const bool DEBUG = true;

    private const float YAW_EASE = 0.15f;

    private const float SPLASH_SPEED = 0.5f;
    private const float SPLASH_INTERVAL = 0.15f;
    private float mSplashTimer;

    private const float WATER_DRAG = .9f;
    /// <summary>Paddling top speed is PADDLE_ACCEL divided by one minus WATER_DRAG, about 6 blocks per second</summary>
    private const float PADDLE_ACCEL = .6f;
    private const float BREAK_SPEED = .2f;

    private Vector3 mPrevPosition;
    private float mPrevYaw;

    public override bool IsPhysicallySolid => true;

    public override float Width => 1.4f;

    public override float Height => 0.6f;

    public override float Scale { get; set; } = 8f;

    public override Vector3 RiderOffset => new(0f, -0.5f, 0f);

    public BoatEntity(Vector3 position)
    {
        Position = position;
        InitShader();

        // A missing or broken model shouldn't crash the game; a server has none to load
        try
        {
            Model = RenderBackend.Current.LoadModel(BOAT_MODEL, BOAT_TEXTURE);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Boat] Failed to load {BOAT_MODEL}: {ex.Message}");
            Model = null;
        }
    }

    public override void Tick(World world)
    {
        if(!IsAlive)
            return;

        mPrevPosition = Position;

        if (Rider == null)
            mPrevYaw = Yaw;

        float? surfaceY = WaterSurfaceY(world, Position);
        float depth = surfaceY.HasValue ? surfaceY.Value - Position.Y : -1f;
        bool inWater = depth > 0f;

        var velocity = Velocity;

        velocity.Y -= Physics.GRAVITY * TickSystem.TICK_DURATION;
        if (inWater)
        {
            velocity.Y += MathF.Min(depth * BUOYANCY_SPRING, BUOYANCY_MAX_ACCEL) * TickSystem.TICK_DURATION;
            velocity.Y -= velocity.Y * MathF.Min(VERTICAL_DAMPING * TickSystem.TICK_DURATION, 1f);
        }
        else
        {
            velocity.Y = MathF.Max(velocity.Y, -Physics.TERMINAL_VEL);
        }

        if (inWater)
        {
            velocity.X *= WATER_DRAG;
            velocity.Z *= WATER_DRAG;
        }

        Velocity = velocity;

        float horizontalSpeedBefore = new Vector2(Velocity.X, Velocity.Z).Length();

        Vector3 frameVelocity = Velocity * TickSystem.TICK_DURATION;
        var box = GetBoundingBox();
        var actual = Physics.MoveWithCollision(world, box, frameVelocity);
        Position += actual;

        bool collidedHor = MathF.Abs(actual.X) < Math.Abs(frameVelocity.X) - .001f ||
                           Math.Abs(actual.Z) < MathF.Abs(frameVelocity.Z) - .001f;
        if (horizontalSpeedBefore > BREAK_SPEED && collidedHor)
        {
            Break(world);
        }

        mSplashTimer -= TickSystem.TICK_DURATION;
        if (inWater && horizontalSpeedBefore > SPLASH_SPEED && mSplashTimer <= 0f)
        {
            mSplashTimer = SPLASH_INTERVAL;
            Vector3 bow = Position + new Vector3(MathF.Cos(Yaw), 0f, MathF.Sin(Yaw)) * (Width * 0.5f);
            GameContext.Current.ParticleSystem.SpawnSplashParticle(new Vector3(bow.X, surfaceY ?? Position.Y, bow.Z),
                new Vector3(Velocity.X, 0f, Velocity.Z));
        }

        if (Rider != null)
            Rider.Position = Position + RiderOffset;
    }

    private static float? WaterSurfaceY(World world, Vector3 pos)
    {
        int bx = (int)MathF.Floor(pos.X);
        int bz = (int)MathF.Floor(pos.Z);
        int top = (int)MathF.Floor(pos.Y) + 1;

        for (int y = top; y >= top - 2; y--)
        {
            if (world.GetBlock(bx, y, bz) == BlockType.Water)
                return y + BlockFluid.SurfaceHeight(world.GetMetadata(bx, y, bz));
        }

        return null;
    }

    public override void ApplyRiderInput(PlayerInput input)
    {
        if (Rider is not Player p)
        {
            return;
        }

        // Saved before Yaw changes so DrawModel can interpolate
        mPrevYaw = Yaw;

        float targetYaw = float.DegreesToRadians(p.Camera.Yaw);
        Yaw = LerpAngle(Yaw, targetYaw, YAW_EASE);

        float forward = (input.IsMovingForward ? 1f : 0f) - (input.IsMovingBack ? 1f : 0f);
        Velocity += new Vector3(MathF.Cos(Yaw), 0, MathF.Sin(Yaw)) * (forward * PADDLE_ACCEL);
        
    }

    public override void TakeDamage(int amount)
    {
        Break(GameContext.Current.GetWorld);
    }

    private void Break(World world)
    {
        Rider?.Dismount();
        DroppedItemEntity.SpawnEach(world, Position, ItemStack.FromBlock(BlockType.Planks, 3));
        DroppedItemEntity.SpawnEach(world, Position, ItemStack.FromItem(ItemType.Stick, 2));
        IsAlive = false;
    }

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        if (Model == null)
            return;

        float t = Math.Clamp(PartialTick, 0f, 1f);
        Vector3 pos = Vector3.Lerp(mPrevPosition, Position, t);
        pos.Y += VISUAL_LIFT;
        float yaw = LerpAngle(mPrevYaw, Yaw, t);

        // Yaw turns toward positive Z but CreateRotationY turns toward negative Z, so the drawn rotation is negated
        Matrix4x4 mvp = Matrix4x4.CreateScale(Scale) * Matrix4x4.CreateRotationY(-yaw) * Matrix4x4.CreateTranslation(pos) * view * projection;
        DrawPart(Model, mvp);
    }
}