using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.GameEntity;

/// <summary>The fishing hook: flies, sticks in blocks, hooks mobs and bobs in water until a bite; draws float and line.</summary>
public class BobberEntity : ThrownEntityBase
{
    protected override ItemType IconItem => ItemType.FishingRod;

    private const string BOBBER_TEXTURE = "Resources/Misc/bobber.png";
    private const string LINE_TEXTURE = "Resources/Misc/fishing_line.png";

    private const float LAUNCH_SPEED = 1.5f;
    private const float GRAVITY = 0.04f;
    private const float AIR_DRAG = 0.92f;
    private const float HEIGHT = 0.25f;
    private const int OWNER_GRACE = 5;
    private const int STUCK_DESPAWN_TICKS = 1200;
    private const int MAX_AGE_TICKS = 12000;
    private const float MAX_ROD_DISTANCE = 32f;
    private const int LINE_SEGMENTS = 16;

    private static readonly Random sRandom = new();

    private readonly Entity mAngler;
    private bool mIsInGround;
    private int mTicksInGround, mTicksInAir, mTicksCatchable, mAge;
    private Entity? mHooked;

    private IRenderHandle? mBobberMesh, mBobberTexture, mLineTexture;

    public BobberEntity(Entity owner) : base(owner)
    {
        mAngler = owner;
        Height = HEIGHT;
        Velocity = Vector3.Normalize(Velocity) * LAUNCH_SPEED;
    }

    protected override void OnHitBlock(World world, Vector3i blockPos) { }
    protected override void OnHitEntity(World world, Entity target) { }

    private static bool HoldingRod()
    {
        var stack = GameContext.Current.Hotbar?.GetSelectedStack();
        return stack.HasValue && stack.Value.Item == ItemType.FishingRod;
    }

    public override void Tick(World world)
    {
        if (mAngler is Player { IsAlive: true } player && GameContext.Current.GetPlayer == player)
        {
            if (!HoldingRod() || Vector3.DistanceSquared(Position, player.Position) > MAX_ROD_DISTANCE * MAX_ROD_DISTANCE)
            {
                IsAlive = false;
                return;
            }
        }
        else if (!mAngler.IsAlive)
        {
            IsAlive = false;
            return;
        }

        if (mHooked != null)
        {
            if (!mHooked.IsAlive)
            {
                mHooked = null;
            }
            else
            {
                Position = new Vector3(mHooked.Position.X, mHooked.Position.Y + mHooked.Height * 0.8f, mHooked.Position.Z);
                return;
            }
        }

        if (mIsInGround)
        {
            if (++mTicksInGround >= STUCK_DESPAWN_TICKS)
                IsAlive = false;
            return;
        }

        if (++mAge > MAX_AGE_TICKS)
        {
            IsAlive = false;
            return;
        }

        mTicksInAir++;

        if (TryHit(world))
            return;

        Position += Velocity;
        TickWaterPhysics(world);
    }

    /// <summary>Returns true if this tick ended in a hit (block or mob) so no movement should follow</summary>
    private bool TryHit(World world)
    {
        float speed = Velocity.Length();
        if (speed <= 0f)
            return false;

        Vector3 dir = Velocity / speed;
        var blockHit = world.Raycast(Position, dir, speed, solidOnly: true);

        Entity? hit = null;
        float hitDist = float.MaxValue;
        foreach (var entity in world.Entities)
        {
            if (entity == this || !entity.IsAlive || entity is ThrownEntityBase || !entity.IsTargetable)
                continue;
            if (entity == mAngler && mTicksInAir < OWNER_GRACE)
                continue;

            if (entity.IsLookedAt(Position, dir, speed + 1f, out float dist) && dist < hitDist && dist <= speed + 1f)
            {
                hit = entity;
                hitDist = dist;
            }
        }

        bool entityCloser = hit != null && (blockHit.Type != RaycastHitType.Block || hitDist < blockHit.Distance);
        if (entityCloser)
        {
            hit!.TakeDamage(0);
            mHooked = hit;
            Velocity = Vector3.Zero;
            return true;
        }

        if (blockHit.Type == RaycastHitType.Block)
        {
            Position += dir * blockHit.Distance;
            Velocity = Vector3.Zero;
            mIsInGround = true;
            return true;
        }

        return false;
    }

    /// <summary>Buoyancy: the submerged share of the 0.25 tall box pushes it up so it floats half under; a bite drags it down</summary>
    private void TickWaterPhysics(World world)
    {
        float submerged = 0f;
        const int SLICES = 5;
        for (int i = 0; i < SLICES; i++)
        {
            float y = Position.Y + HEIGHT * (i + 0.5f) / SLICES;
            int bx = (int)MathF.Floor(Position.X), by = (int)MathF.Floor(y), bz = (int)MathF.Floor(Position.Z);
            if (world.GetBlock(bx, by, bz) != BlockType.Water)
                continue;

            bool waterAbove = world.GetBlock(bx, by + 1, bz) == BlockType.Water;
            if (waterAbove || y - by < 0.9f)
                submerged += 1f / SLICES;
        }

        float drag = AIR_DRAG;
        if (mIsInGround)
            drag = 0.5f;

        var v = Velocity;

        if (submerged > 0f)
        {
            if (mTicksCatchable > 0)
            {
                mTicksCatchable--;
            }
            else if (sRandom.Next(500) == 0)
            {
                mTicksCatchable = sRandom.Next(30) + 10;
                v.Y -= 0.2f;
                GameContext.Current.ParticleSystem?.SpawnWaterEntrySplash(Position, Width, MathF.Floor(Position.Y) + 1f);
            }
        }

        if (mTicksCatchable > 0)
            v.Y -= (float)(sRandom.NextDouble() * sRandom.NextDouble() * sRandom.NextDouble()) * 0.2f;

        v.Y += GRAVITY * (submerged * 2f - 1f);
        if (submerged > 0f)
        {
            drag *= 0.9f;
            v.Y *= 0.8f;
        }

        Velocity = v * drag;
    }

    public int CatchFish()
    {
        int damage = 0;
        Vector3 toAngler = mAngler.Position + new Vector3(0f, 1f, 0f) - Position;
        float dist = toAngler.Length();

        if (mHooked != null)
        {
            mHooked.Velocity += toAngler * 2f + new Vector3(0f, MathF.Sqrt(dist) * 1.6f, 0f);
            damage = 3;
        }
        else if (mTicksCatchable > 0)
        {
            var fish = new DroppedItemEntity(Position, ItemStack.FromItem(ItemType.RawFish));
            fish.Velocity = toAngler * 2f + new Vector3(0f, MathF.Sqrt(dist) * 1.6f, 0f);
            GameContext.Current.GetWorld.AddEntity(fish);
            damage = 1;
        }

        if (mIsInGround)
            damage = 2;

        IsAlive = false;
        return damage;
    }

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        var camPos = GameContext.Current.GetPlayer.Camera.Position;

        DrawFloat(view, projection, camPos);
        DrawLine(view, projection, camPos);
    }

    private void DrawFloat(Matrix4x4 view, Matrix4x4 projection, Vector3 camPos)
    {
        if (mBobberMesh == null)
        {
            const float h = 0.25f;
            var verts = new List<float>();
            void V(float x, float y, float u, float v) => verts.AddRange([x, y, 0f, u, v, 0f, 0f, 1f]);
            V(-h, -h, 0, 0); V(h, -h, 1, 0); V(h, h, 1, 1);
            V(-h, -h, 0, 0); V(h, h, 1, 1); V(-h, h, 0, 1);
            mBobberMesh = RenderBackend.Current.CreateMesh(verts.ToArray(), 6);
            mBobberTexture = RenderBackend.Current.LoadTexture(BOBBER_TEXTURE);
        }

        if (mBobberMesh == null)
            return;

        float dx = camPos.X - Position.X, dz = camPos.Z - Position.Z;
        var mvp = Matrix4x4.CreateRotationY(MathF.Atan2(dx, dz))
                  * Matrix4x4.CreateTranslation(Position + new Vector3(0f, HEIGHT * 0.5f, 0f))
                  * view * projection;
        RenderBackend.Current.DrawMesh(mBobberMesh, mBobberTexture, mvp, doubleSided: true);
    }

    /// <summary>The line: 17 points sagging from the rod tip to the float, drawn as thin camera facing ribbons</summary>
    private void DrawLine(Matrix4x4 view, Matrix4x4 projection, Vector3 camPos)
    {
        Vector3 tip;
        if (mAngler == GameContext.Current.GetPlayer)
        {
            var cam = GameContext.Current.GetPlayer.Camera;
            Vector3 up = Vector3.Normalize(Vector3.Cross(cam.Right, cam.Front));
            tip = cam.Position + cam.Front * 0.8f + cam.Right * 0.45f + up * -0.1f;
        }
        else
        {
            Vector3 toBob = Position - mAngler.Position;
            toBob.Y = 0f;
            Vector3 hand = toBob.LengthSquared() > 1e-4f ? Vector3.Normalize(toBob) * 0.6f : Vector3.Zero;
            tip = mAngler.Position + new Vector3(0f, 1.3f, 0f) + hand;
        }

        Vector3 bob = Position + new Vector3(0f, 0.25f, 0f);
        Vector3 d = tip - bob;

        var pts = new Vector3[LINE_SEGMENTS + 1];
        for (int i = 0; i <= LINE_SEGMENTS; i++)
        {
            float f = (float)i / LINE_SEGMENTS;
            pts[i] = new Vector3(d.X * f, d.Y * (f * f + f) * 0.5f + 0.25f, d.Z * f) + bob - Position;
        }

        var verts = new List<float>(LINE_SEGMENTS * 6 * 8);
        for (int i = 0; i < LINE_SEGMENTS; i++)
        {
            Vector3 mid = (pts[i] + pts[i + 1]) * 0.5f + Position;
            Vector3 seg = pts[i + 1] - pts[i];
            Vector3 side = Vector3.Cross(seg, camPos - mid);
            if (side.LengthSquared() < 1e-10f)
                continue;
            side = Vector3.Normalize(side) * 0.006f;

            Vector3 a = pts[i] - side, b = pts[i] + side, c = pts[i + 1] + side, e = pts[i + 1] - side;
            void V(Vector3 p) => verts.AddRange([p.X, p.Y, p.Z, 0.5f, 0.5f, 0f, 1f, 0f]);
            V(a); V(b); V(c); V(a); V(c); V(e);
        }

        if (verts.Count == 0)
            return;

        mLineTexture ??= RenderBackend.Current.LoadTexture(LINE_TEXTURE);
        var mesh = RenderBackend.Current.CreateMesh(verts.ToArray(), verts.Count / ItemMesh.VERTEX_STRIDE);
        if (mesh == null)
            return;

        RenderBackend.Current.DrawMesh(mesh, mLineTexture, Matrix4x4.CreateTranslation(Position) * view * projection, doubleSided: true);
        mesh.Dispose();
    }

    public override void Dispose()
    {
        mBobberMesh?.Dispose();
        mBobberTexture?.Dispose();
        mLineTexture?.Dispose();
        base.Dispose();
    }
}
