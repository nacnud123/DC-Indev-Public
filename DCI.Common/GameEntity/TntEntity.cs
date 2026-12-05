using DCI.Core;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Utils;

namespace DCI.GameEntity;

/// <summary>Lit TNT: hops out of its block, tumbles and bounces under its own physics, flashes, swells, then explodes</summary>
public class TntEntity : Entity
{
    public const int FUSE_TICKS = 4 * TickSystem.TPS;

    private const float EXPLOSION_SIZE = 4f;

    private const float HOP_SPEED = 4f;
    private const float NUDGE_SPEED = 0.4f;

    private const float FALL_ACCEL_PER_TICK = 0.8f;
    private const float AIR_DRAG_PER_TICK = 0.98f;
    private const float GROUND_FRICTION = 0.7f;

    private const float BOUNCE = 0.5f;
    private const float BOUNCE_STOP = 0.5f;

    private const int FLASH_TICKS = 5;
    private const float FLASH_MIN = 0.3f;
    private const float FLASH_MAX = 0.8f;

    private const int SWELL_TICKS = 10;
    private const float SWELL = 0.3f;

    private const int VERTEX_STRIDE = 8;

    private readonly IRenderHandle? mWorldAtlas;
    private IRenderHandle? mMesh;
    private int mVertexCount;

    private int mFuse;

    /// <summary>Position is the bottom centre, like every entity; the atlas comes from the backend so it works without a GPU</summary>
    public TntEntity(Vector3 position, int fuseTicks = FUSE_TICKS)
    {
        Position = position;
        Width = 0.98f;
        Height = 0.98f;

        mFuse = Math.Max(1, fuseTicks);

        float angle = (GameContext.Current?.GameRandom ?? Random.Shared).NextSingle() * MathF.Tau;
        Velocity = new Vector3(MathF.Cos(angle) * NUDGE_SPEED, HOP_SPEED, MathF.Sin(angle) * NUDGE_SPEED);

        mWorldAtlas = RenderBackend.Current.WorldAtlas;
        BuildCubeMesh(BlockRegistry.Get(BlockType.TNT));
        GameContext.Current?.AudioManager.PlayAudio("Resources/Audio/TNTHiss.ogg", GameContext.Current.AudioManager.SfxVol);
    }

    public int Fuse => mFuse;

    public override float ShadowSize => 0f;

    public override void TakeDamage(int amount) { }

    /// <summary>Builds a plain textured cube by hand (36 vertices) once on spawn, not every frame</summary>
    private void BuildCubeMesh(Block block)
    {
        var top = block.TopTextureCoords;
        var side = block.SideTextureCoords;

        float u0t = top.TopLeft.X, v0t = top.TopLeft.Y, u1t = top.BottomRight.X, v1t = top.BottomRight.Y;
        float u0s = side.TopLeft.X, v0s = side.TopLeft.Y, u1s = side.BottomRight.X, v1s = side.BottomRight.Y;

        var verts = new List<float>();

        V(verts, 0, 0, 1, u0s, v0s, 0, 0, 1);
        V(verts, 1, 1, 1, u1s, v1s, 0, 0, 1);
        V(verts, 0, 1, 1, u0s, v1s, 0, 0, 1);
        V(verts, 0, 0, 1, u0s, v0s, 0, 0, 1);
        V(verts, 1, 0, 1, u1s, v0s, 0, 0, 1);
        V(verts, 1, 1, 1, u1s, v1s, 0, 0, 1);

        V(verts, 0, 0, 0, u1s, v0s, 0, 0, -1);
        V(verts, 0, 1, 0, u1s, v1s, 0, 0, -1);
        V(verts, 1, 1, 0, u0s, v1s, 0, 0, -1);
        V(verts, 0, 0, 0, u1s, v0s, 0, 0, -1);
        V(verts, 1, 1, 0, u0s, v1s, 0, 0, -1);
        V(verts, 1, 0, 0, u0s, v0s, 0, 0, -1);

        V(verts, 0, 1, 0, u0t, v0t, 0, 1, 0);
        V(verts, 1, 1, 1, u1t, v1t, 0, 1, 0);
        V(verts, 1, 1, 0, u1t, v0t, 0, 1, 0);
        V(verts, 0, 1, 0, u0t, v0t, 0, 1, 0);
        V(verts, 0, 1, 1, u0t, v1t, 0, 1, 0);
        V(verts, 1, 1, 1, u1t, v1t, 0, 1, 0);

        V(verts, 0, 0, 0, u0t, v1t, 0, -1, 0);
        V(verts, 1, 0, 0, u1t, v1t, 0, -1, 0);
        V(verts, 1, 0, 1, u1t, v0t, 0, -1, 0);
        V(verts, 0, 0, 0, u0t, v1t, 0, -1, 0);
        V(verts, 1, 0, 1, u1t, v0t, 0, -1, 0);
        V(verts, 0, 0, 1, u0t, v0t, 0, -1, 0);

        V(verts, 1, 0, 0, u1s, v0s, 1, 0, 0);
        V(verts, 1, 1, 0, u1s, v1s, 1, 0, 0);
        V(verts, 1, 1, 1, u0s, v1s, 1, 0, 0);
        V(verts, 1, 0, 0, u1s, v0s, 1, 0, 0);
        V(verts, 1, 1, 1, u0s, v1s, 1, 0, 0);
        V(verts, 1, 0, 1, u0s, v0s, 1, 0, 0);

        V(verts, 0, 0, 1, u1s, v0s, -1, 0, 0);
        V(verts, 0, 1, 1, u1s, v1s, -1, 0, 0);
        V(verts, 0, 1, 0, u0s, v1s, -1, 0, 0);
        V(verts, 0, 0, 1, u1s, v0s, -1, 0, 0);
        V(verts, 0, 1, 0, u0s, v1s, -1, 0, 0);
        V(verts, 0, 0, 0, u0s, v0s, -1, 0, 0);

        float[] arr = verts.ToArray();
        mVertexCount = arr.Length / VERTEX_STRIDE;

        mMesh = RenderBackend.Current.CreateMesh(arr, mVertexCount);
    }

    private static void V(List<float> v, float px, float py, float pz, float u, float vv, float nx, float ny, float nz)
    {
        v.Add(px);
        v.Add(py);
        v.Add(pz);
        v.Add(u);
        v.Add(vv);
        v.Add(nx);
        v.Add(ny);
        v.Add(nz);
    }

    /// <summary>Its own physics rather than Entity.Tick's, which would stop it dead on landing instead of bouncing</summary>
    public override void Tick(World world)
    {
        float dt = TickSystem.TICK_DURATION;
        var v = Velocity;

        if (!ApplyFluidForces(world, Position, ref v))
            v.Y -= FALL_ACCEL_PER_TICK;

        var wanted = v * dt;
        var moved = Physics.MoveWithCollision(world, GetBoundingBox(), wanted);
        Position += moved;

        bool landed = wanted.Y < 0f && moved.Y > wanted.Y * 0.99f;
        bool hitCeiling = wanted.Y > 0f && moved.Y < wanted.Y * 0.99f;
        IsOnGround = landed || (wanted.Y == 0f && IsOnGround);

        if (MathF.Abs(moved.X) < MathF.Abs(wanted.X) * 0.99f) v.X = 0f;
        if (MathF.Abs(moved.Z) < MathF.Abs(wanted.Z) * 0.99f) v.Z = 0f;
        if (hitCeiling) v.Y = 0f;

        v *= AIR_DRAG_PER_TICK;

        if (landed)
        {
            v.X *= GROUND_FRICTION;
            v.Z *= GROUND_FRICTION;
            v.Y = -v.Y * BOUNCE;
            if (v.Y < BOUNCE_STOP)
                v.Y = 0f;
        }

        Velocity = v;

        if (--mFuse <= 0)
        {
            ExplosionUtil.Trigger(world, Position + new Vector3(0f, Height * 0.5f, 0f), EXPLOSION_SIZE, this);
            IsAlive = false;
            return;
        }

        EmitSmoke();
    }

    /// <summary>Client copy of the server's TNT: burns its own fuse for the flash and smoke; only the server explodes it</summary>
    protected override void TickProxyAnimation()
    {
        if (mFuse > 0)
            mFuse--;

        EmitSmoke();
    }

    public void SetFuse(int ticks) => mFuse = Math.Max(1, ticks);

    /// <summary>Top centre of the cube; the spawner adds its block corner offset, so that's taken back off first</summary>
    private void EmitSmoke() =>
        GameContext.Current?.ParticleSystem?.SpawnSmokeParticle(Position + new Vector3(-0.5f, Height - 0.7f, -0.5f));

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        if (mMesh == null)
            return;

        // Brighter as the fuse runs down; measured against a full fuse so a chain lit TNT starts out bright
        float burnt = 1f - (float)mFuse / FUSE_TICKS;
        bool flashOn = mFuse / FLASH_TICKS % 2 == 0;
        RenderBackend.Current.SetFloat("uHitFlash", flashOn ? FLASH_MIN + (FLASH_MAX - FLASH_MIN) * burnt : 0f);

        // Swells about its own centre, eased in hard so it only really puffs up at the very end
        float t = Math.Clamp(1f - (mFuse - PartialTick) / SWELL_TICKS, 0f, 1f);
        float scale = 1f + SWELL * t * t * t * t;

        var mvp = Matrix4x4.CreateTranslation(-0.5f, -0.5f, -0.5f)
                  * Matrix4x4.CreateScale(scale)
                  * Matrix4x4.CreateTranslation(0f, 0.5f, 0f)
                  * Matrix4x4.CreateTranslation(Position) * view * projection;

        RenderBackend.Current.DrawMesh(mMesh, mWorldAtlas, mvp);
    }

    public override void Dispose()
    {
        mMesh?.Dispose();
        mMesh = null;
    }
}
