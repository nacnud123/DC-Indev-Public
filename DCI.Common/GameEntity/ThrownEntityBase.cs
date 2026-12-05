using DCI.Core;
using DCI.Items;
using DCI.Net;
using DCI.Rendering;
using DCI.Terrain;

namespace DCI.GameEntity;

/// <summary>Shared flight for thrown items: launched from the eye, raycast against blocks and mobs, gone on hit.</summary>
public abstract class ThrownEntityBase : Entity
{
    public override bool IsTargetable => false;
    public override float ShadowSize => 0f;

    protected const float SPEED = 1.5f;
    private const float SPREAD = 0.0075f;
    protected const float GRAVITY = 0.03f;
    protected const float DRAG = 0.99f;
    private const int DESPAWN_TICKS = 1200;
    private const int OWNER_GRACE = 5;

    private readonly Entity mOwner;

    public Entity Owner => mOwner;
    private int mAge;
    private int mTicksInAir;

    protected ThrownEntityBase(Entity owner)
    {
        mOwner = owner;
        Width = 0.25f;
        Height = 0.25f;

        var player = owner as Player;
        float yawDeg = player != null ? player.Camera.Yaw : float.RadiansToDegrees(owner.Yaw);
        float pitchDeg = player != null ? player.Camera.Pitch : 0f;
        float yawRad = float.DegreesToRadians(yawDeg);
        float pitchRad = float.DegreesToRadians(pitchDeg);

        Position = player != null ? player.Camera.Position : owner.Position + new Vector3(0f, Height, 0f);

        float dirX = MathF.Cos(pitchRad) * MathF.Cos(yawRad);
        float dirY = MathF.Sin(pitchRad);
        float dirZ = MathF.Cos(pitchRad) * MathF.Sin(yawRad);

        Position += new Vector3(dirX * 0.3f, dirY * 0.3f - 0.1f, dirZ * 0.3f);
        var rng = GameContext.Current.GameRandom;
        var dir = new Vector3(dirX + Gaussian(rng) * SPREAD, dirY + Gaussian(rng) * SPREAD, dirZ + Gaussian(rng) * SPREAD);
        Velocity = Vector3.Normalize(dir) * SPEED;
    }

    private static float Gaussian(Random rng)
    {
        // Box-Muller
        double u = 1.0 - rng.NextDouble(), v = rng.NextDouble();
        return (float)(Math.Sqrt(-2.0 * Math.Log(u)) * Math.Cos(2.0 * Math.PI * v));
    }

    protected abstract void OnHitBlock(World world, Vector3i blockPos);
    protected abstract void OnHitEntity(World world, Entity target);

    protected bool mStayAliveAfterHit;

    protected abstract ItemType IconItem { get; }

    protected void Burst()
    {
        Vector3 dir = Velocity.LengthSquared() > 0f ? Vector3.Normalize(Velocity) : Vector3.Zero;
        var at = Position - dir * 0.1f;
        var cell = new Vector3i((int)MathF.Floor(at.X), (int)MathF.Floor(at.Y), (int)MathF.Floor(at.Z));

        int Frac(float v, int c) => Math.Clamp((int)((v - c) * 128f), 0, 127);
        int data = Frac(at.X, cell.X) | Frac(at.Y, cell.Y) << 7 | Frac(at.Z, cell.Z) << 14 | (int)IconItem << 21;
        GameContext.Current.PlayEffect(EffectId.ThrownBurst, cell, data);
    }

    private IRenderHandle? mMesh;
    private IRenderHandle? mAtlas;

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        if (mMesh == null)
        {
            var arr = ItemMesh.Build(ItemStack.FromItem(IconItem));
            mMesh = RenderBackend.Current.CreateMesh(arr, arr.Length / ItemMesh.VERTEX_STRIDE);
            mAtlas = RenderBackend.Current.ItemAtlas;
        }

        var viewer = GameContext.Current.GetPlayer;
        float dx = viewer.Camera.Position.X - Position.X;
        float dz = viewer.Camera.Position.Z - Position.Z;

        Matrix4x4 mvp =
            Matrix4x4.CreateRotationY(MathF.Atan2(dx, dz))
            * Matrix4x4.CreateTranslation(Position)
            * view
            * projection;

        if (mMesh != null)
        {
            RenderBackend.Current.DrawMesh(mMesh, mAtlas, mvp);
        }
    }

    public override void Dispose() => mMesh?.Dispose();

    public override void Tick(World world)
    {
        mTicksInAir++;
        mAge++;
        if (mAge >= DESPAWN_TICKS)
        {
            IsAlive = false;
            return;
        }

        float speed = Velocity.Length();
        Vector3 dir = speed > 0f ? Velocity / speed : Vector3.Zero;

        var blockHit = world.Raycast(Position, dir, speed, solidOnly: true);

        Entity? hitEntity = null;
        float hitEntityDist = float.MaxValue;

        var player = world.NearestPlayerTo(Position);
        if (player != null && (player != mOwner || mTicksInAir >= OWNER_GRACE))
        {
            if (player.IsAlive && player.IsLookedAt(Position, dir, speed + 1f, out float playerDist)
                                && playerDist <= speed + 1f)
            {
                hitEntity = player;
                hitEntityDist = playerDist;
            }
        }

        foreach (var entity in world.Entities)
        {
            if (entity == this || entity == mOwner && mTicksInAir < OWNER_GRACE)
                continue;
            if (!entity.IsAlive || entity is ThrownEntityBase)
                continue;

            if (entity.IsLookedAt(Position, dir, speed + 1f, out float dist)
                && dist < hitEntityDist && dist <= speed + 1f)
            {
                hitEntity = entity;
                hitEntityDist = dist;
            }
        }

        bool entityCloser = hitEntity != null
            && (blockHit.Type != RaycastHitType.Block || hitEntityDist < blockHit.Distance);

        if (entityCloser)
        {
            OnHitEntity(world, hitEntity!);
            if (!mStayAliveAfterHit)
                IsAlive = false;
            return;
        }

        if (blockHit.Type == RaycastHitType.Block)
        {
            Position += dir * blockHit.Distance;
            OnHitBlock(world, blockHit.BlockPos);
            if (!mStayAliveAfterHit)
                IsAlive = false;
            return;
        }

        Position += Velocity;
        Velocity = new Vector3(Velocity.X * DRAG, Velocity.Y * DRAG - GRAVITY, Velocity.Z * DRAG);
    }
}
