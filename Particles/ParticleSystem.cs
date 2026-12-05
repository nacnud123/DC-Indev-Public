using Silk.NET.OpenGL;
using System.Runtime.InteropServices;
using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Rendering;
using Shader = DCI.Rendering.Shader;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Utils;

namespace DCI.Particles;

/// <summary>Block debris and particles.png billboards, each drawn with one instanced draw call</summary>
public class ParticleSystem : IDisposable, IParticleSpawner
{
    private const int MAX_PARTICLES = 256;

    private const int QUAD_VERTEX_COUNT = 6;

    private readonly List<BlockParticle> mParticles = new();
    private readonly List<BlockParticle> mItemParticles = new();
    private readonly List<SmokeParticle> mSmokeParticles = new();
    private readonly InstanceData[] mInstanceBuffer = new InstanceData[MAX_PARTICLES];
    private readonly SmokeInstanceData[] mSmokeInstanceBuffer = new SmokeInstanceData[MAX_PARTICLES];
    private readonly uint mVao;
    private readonly uint mVbo;
    private readonly uint mInstanceVbo;
    private readonly Shader mShader;
    private readonly Random mRandom = new();

    private readonly uint mSmokeVao;
    private readonly uint mSmokeInstanceVbo;
    private readonly Shader mSmokeShader;

    private static readonly float[] QuadVertices =
    {
        -0.5f, -0.5f, 0f, 0f, 0f,
        0.5f, -0.5f, 0f, 1f, 0f,
        0.5f, 0.5f, 0f, 1f, 1f,
        0.5f, 0.5f, 0f, 1f, 1f,
        -0.5f, 0.5f, 0f, 0f, 1f,
        -0.5f, -0.5f, 0f, 0f, 0f,
    };

    /// <summary>Sequential layout so the struct uploads raw and matches the shader's attribute offsets</summary>
    [StructLayout(LayoutKind.Sequential)] private struct InstanceData
    {
        /// <summary>Scale then translate; 64 bytes, read as attributes 2 to 5, one per row</summary>
        public Matrix4x4 ModelMatrix;

        /// <summary>(uvOffset.xy, uvSize.xy): the sub tile this instance samples</summary>
        public Vector4 UVRegion;

        public Vector3 Tint;
    }

    [StructLayout(LayoutKind.Sequential)] private struct SmokeInstanceData
    {
        public Matrix4x4 ModelMatrix;

        public float Alpha;

        /// <summary>Multiplied into the greyscale particles.png texel, so the same frames draw grey smoke and green voltite dust</summary>
        public Vector3 Color;
        public Vector4 UVRegion;
    }

    public ParticleSystem()
    {
        var gl = GlContext.Gl;
        mShader = new Shader(File.ReadAllText("Shaders/ParticleVert.glsl"),
            File.ReadAllText("Shaders/ParticleFrag.glsl"));

        mVao = gl.GenVertexArray();
        gl.BindVertexArray(mVao);

        // Shared unit quad (xyz + uv), uploaded once; instances differ only by their attributes
        mVbo = gl.GenBuffer();
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVbo);
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, QuadVertices, BufferUsageARB.StaticDraw);

        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, (uint)(5 * sizeof(float)), 0);
        gl.EnableVertexAttribArray(0);

        gl.VertexAttribPointer(1, 2, GLEnum.Float, false, (uint)(5 * sizeof(float)), (nint)(3 * sizeof(float)));
        gl.EnableVertexAttribArray(1);

        // Instance buffer reserved at MAX_PARTICLES and refilled each frame with BufferSubData
        mInstanceVbo = gl.GenBuffer();
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mInstanceVbo);
        unsafe
        {
            gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(MAX_PARTICLES * Marshal.SizeOf<InstanceData>()), null,
                BufferUsageARB.DynamicDraw);
        }

        SetupInstanceAttributes(gl);

        gl.BindVertexArray(0);

        mSmokeShader = new Shader(File.ReadAllText("Shaders/SmokeVert.glsl"),
            File.ReadAllText("Shaders/SmokeFrag.glsl"));

        mSmokeVao = gl.GenVertexArray();
        gl.BindVertexArray(mSmokeVao);

        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVbo);

        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, (uint)(5 * sizeof(float)), 0);
        gl.EnableVertexAttribArray(0);

        gl.VertexAttribPointer(1, 2, GLEnum.Float, false, (uint)(5 * sizeof(float)), (nint)(3 * sizeof(float)));
        gl.EnableVertexAttribArray(1);

        mSmokeInstanceVbo = gl.GenBuffer();
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mSmokeInstanceVbo);
        unsafe
        {
            gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(MAX_PARTICLES * Marshal.SizeOf<SmokeInstanceData>()),
                null, BufferUsageARB.DynamicDraw);
        }

        SetupSmokeInstanceAttributes(gl);

        gl.BindVertexArray(0);
    }

    /// <summary>A matrix is split across attributes 2 to 5, one row each, advancing per instance</summary>
    private void SetupInstanceAttributes(GL gl)
    {
        uint stride = (uint)Marshal.SizeOf<InstanceData>();

        // Matrix rows go to attributes 2 to 5, 16 bytes apart
        for (uint i = 0; i < 4; i++)
        {
            gl.VertexAttribPointer(2 + i, 4, GLEnum.Float, false, stride, (nint)(i * 16));
            gl.EnableVertexAttribArray(2 + i);
            gl.VertexAttribDivisor(2 + i, 1);
        }

        // UVRegion (vec4) is attribute 6, right after the 64 byte matrix
        gl.VertexAttribPointer(6, 4, GLEnum.Float, false, stride, 64);
        gl.EnableVertexAttribArray(6);
        gl.VertexAttribDivisor(6, 1);
        // Tint (vec3) is attribute 7, right after the UV region
        gl.VertexAttribPointer(7, 3, GLEnum.Float, false, stride, 80);
        gl.EnableVertexAttribArray(7);
        gl.VertexAttribDivisor(7, 1);
    }

    /// <summary>Same matrix split as SetupInstanceAttributes, with Alpha as attribute 6</summary>
    private void SetupSmokeInstanceAttributes(GL gl)
    {
        uint stride = (uint)Marshal.SizeOf<SmokeInstanceData>();

        for (uint i = 0; i < 4; i++)
        {
            gl.VertexAttribPointer(2 + i, 4, GLEnum.Float, false, stride, (nint)(i * 16));
            gl.EnableVertexAttribArray(2 + i);
            gl.VertexAttribDivisor(2 + i, 1);
        }

        // Alpha is attribute 6, right after the 64 byte matrix
        gl.VertexAttribPointer(6, 1, GLEnum.Float, false, stride, 64);
        gl.EnableVertexAttribArray(6);
        gl.VertexAttribDivisor(6, 1);

        // Color (vec3) is attribute 7, right after Alpha
        gl.VertexAttribPointer(7, 3, GLEnum.Float, false, stride, 68);
        gl.EnableVertexAttribArray(7);
        gl.VertexAttribDivisor(7, 1);

        // UV region (vec4) is attribute 8, right after Color
        gl.VertexAttribPointer(8, 4, GLEnum.Float, false, stride, 80);
        gl.EnableVertexAttribArray(8);
        gl.VertexAttribDivisor(8, 1);
    }

    public void SpawnBlockBreakParticles(Vector3 blockPos, BlockType type, byte metadata = 0)
    {
        var tint = TintFor(blockPos, type, metadata);
        var blockUv = BlockRegistry.GetParticleTexture(type);
        int count = mRandom.Next(10, 20);

        for (int i = 0; i < count; i++)
        {
            var particleUv = UvHelper.GetRandomSubTile(blockUv, mRandom);

            mParticles.Add(new BlockParticle()
            {
                Pos = blockPos + new Vector3(RandomRange(0.2f, 0.8f), RandomRange(0.2f, 0.8f), RandomRange(0.2f, 0.8f)),
                Vel = new Vector3(RandomRange(-2f, 2f), RandomRange(1f, 4f), RandomRange(-2f, 2f)),
                UvOffset = particleUv.TopLeft,
                UvSize = particleUv.BottomRight - particleUv.TopLeft,
                Size = RandomRange(0.05f, 0.15f),
                Lifetime = RandomRange(0.5f, 1.5f),
                Gravity = 14f,
                Tint = tint
            });
        }
    }

    public void SpawnItemBreakParticles(Vector3 center, ItemStack stack)
    {
        var tile = ItemRegistry.GetItemCoords(stack.Item);
        var tileSize = tile.BottomRight - tile.TopLeft;
        var pixel = tileSize / 16f;
        int count = mRandom.Next(14, 22);

        for (int i = 0; i < count; i++)
        {
            // From the middle of the icon, where it has pixels; its edges are mostly transparent
            var offset = new Vector2(mRandom.Next(3, 11), mRandom.Next(3, 11)) * pixel;
            var dir = Vector3.Normalize(new Vector3(RandomRange(-1f, 1f), RandomRange(-0.5f, 1f), RandomRange(-1f, 1f)) + new Vector3(0f, 0.001f, 0f));

            mItemParticles.Add(new BlockParticle()
            {
                Pos = center + dir * RandomRange(0f, 0.15f),
                Vel = dir * RandomRange(1.5f, 3.5f) + new Vector3(0f, 1.5f, 0f),
                UvOffset = tile.TopLeft + offset,
                UvSize = pixel * 3f,
                Size = RandomRange(0.04f, 0.08f),
                Lifetime = RandomRange(0.4f, 1.0f),
                Gravity = 14f,
                Tint = stack.IconTint
            });
        }
    }

    private static readonly Vector3 DefaultFoliageTint = new(0.36f, 0.68f, 0.19f);
    private static readonly Vector3 DefaultGrassTint = new(0.49f, 0.74f, 0.33f);

    private static Vector3? ColumnTint(Vector3 blockPos, Func<Chunk, Vector3[]> table)
    {
        int x = (int)MathF.Floor(blockPos.X), z = (int)MathF.Floor(blockPos.Z);
        var chunk = GameContext.Current.GetWorld?.GetChunk(FloorDiv(x, Chunk.WIDTH), FloorDiv(z, Chunk.DEPTH));
        if (chunk == null)
            return null;

        var tint = table(chunk)[
            (x - FloorDiv(x, Chunk.WIDTH) * Chunk.WIDTH) + (z - FloorDiv(z, Chunk.DEPTH) * Chunk.DEPTH) * Chunk.WIDTH];
        return tint == Vector3.Zero ? null : tint;
    }

    private static int FloorDiv(int a, int b) => (int)MathF.Floor((float)a / b);

    private static Vector3 TintFor(Vector3 blockPos, BlockType type, byte metadata)
    {
        switch (type)
        {
            case BlockType.Wool:
                return WoolColorTable.Get(metadata);

            case BlockType.Leaves:
                return ColumnTint(blockPos, chunk => chunk.FoliageTint) ?? DefaultFoliageTint;

            case BlockType.GrassTuft:
                return ColumnTint(blockPos, chunk => chunk.TuftTint) ??
                       ColumnTint(blockPos, chunk => chunk.GrassTint) ?? DefaultGrassTint;

            default:
                return Vector3.One;
        }
    }

    private float RandomParticleLifetime(int extraTicks = 0) =>
        ((int)(8.0 / (mRandom.NextDouble() * 0.8 + 0.2)) + extraTicks) * TickSystem.TICK_DURATION;

    private float RandomParticleSize() => 0.2f * (mRandom.NextSingle() * 0.5f + 0.5f) * 2f;

    private Vector3 RandomParticleKick()
    {
        var dir = new Vector3(mRandom.NextSingle() * 2f - 1f, mRandom.NextSingle() * 2f - 1f,
            mRandom.NextSingle() * 2f - 1f);
        if (dir.LengthSquared() < 1e-6f)
            dir = Vector3.UnitY;
        float speed = (float)(mRandom.NextDouble() + mRandom.NextDouble() + 1.0) * 0.15f * 0.4f;
        return (Vector3.Normalize(dir) * speed + new Vector3(0f, 0.1f, 0f)) * 20f;
    }

    private const float TICKS_PER_SECOND = 20f;

    public void SpawnRainSplashParticle(Vector3 groundPos)
    {
        if (mSmokeParticles.Count >= MAX_PARTICLES)
            return;

        var kick = RandomParticleKick();
        float lifetime = RandomParticleLifetime();
        mSmokeParticles.Add(new SmokeParticle()
        {
            // Scattered around the impact point, just above the surface so it doesn't start inside the block below
            Pos = groundPos + new Vector3(RandomRange(-0.3f, 0.3f), 0.02f, RandomRange(-0.3f, 0.3f)),
            Vel = new Vector3(kick.X * 0.3f, (mRandom.NextSingle() * 0.2f + 0.1f) * TICKS_PER_SECOND, kick.Z * 0.3f),
            Lifetime = lifetime,
            MaxLifetime = lifetime,
            Size = RandomParticleSize(),
            Gravity = 0.06f * TICKS_PER_SECOND * TICKS_PER_SECOND,
            Color = Vector3.One,
            Cell = 19 + mRandom.Next(4),
        });
    }

    public void SpawnSplashParticle(Vector3 position, Vector3 motion = default)
    {
        if (mSmokeParticles.Count >= MAX_PARTICLES)
            return;

        var kick = RandomParticleKick();
        var vel = new Vector3(kick.X * 0.3f, (mRandom.NextSingle() * 0.2f + 0.1f) * TICKS_PER_SECOND, kick.Z * 0.3f);
        // The caller's motion is only used when it is purely horizontal: a boat throwing spray off its bow
        if (motion.Y == 0f && (motion.X != 0f || motion.Z != 0f))
            vel = new Vector3(motion.X, 0.1f * TICKS_PER_SECOND, motion.Z);

        float lifetime = RandomParticleLifetime();
        mSmokeParticles.Add(new SmokeParticle()
        {
            Pos = position,
            Vel = vel,
            Lifetime = lifetime,
            MaxLifetime = lifetime,
            Size = RandomParticleSize(),
            Gravity = 0.04f * TICKS_PER_SECOND * TICKS_PER_SECOND,
            Color = Vector3.One,
            Cell = 20 + mRandom.Next(4),
        });
    }

    public void SpawnWaterEntrySplash(Vector3 position, float width, float surfaceY)
    {
        for (int i = 0; i < 1f + width * 20f; i++)
        {
            float dx = (mRandom.NextSingle() * 2f - 1f) * width;
            float dz = (mRandom.NextSingle() * 2f - 1f) * width;
            SpawnSplashParticle(new Vector3(position.X + dx, surfaceY, position.Z + dz));
        }
    }

    private static readonly Vector3 SmokeColor = new(0.1f, 0.1f, 0.1f);

    private static readonly Vector3 VoltiteSparkColor = new(0.2f, 0.85f, 0.3f);

    public void SpawnSmokeParticle(Vector3 position)
    {
        if (mSmokeParticles.Count >= MAX_PARTICLES)
            return;

        float lifetime = RandomParticleLifetime();
        mSmokeParticles.Add(new SmokeParticle()
        {
            Pos = position + new Vector3(0.5f, 0.7f, 0.5f),
            Vel = RandomParticleKick() * 0.1f,
            Lifetime = lifetime,
            MaxLifetime = lifetime,
            Size = RandomRange(0.05f, 0.1f),
            Color = SmokeColor,
            Cell = 0,
            IsAnimated = true,
        });
    }

    public void SpawnVoltiteSparkParticle(Vector3 position)
    {
        if (mSmokeParticles.Count >= MAX_PARTICLES)
            return;

        float lifetime = RandomRange(0.4f, 0.8f);
        mSmokeParticles.Add(new SmokeParticle()
        {
            Pos = position + new Vector3(0.5f + RandomRange(-0.05f, 0.05f), 0.65f, 0.5f + RandomRange(-0.05f, 0.05f)),
            Vel = new Vector3(RandomRange(-0.05f, 0.05f), RandomRange(0.4f, 0.7f), RandomRange(-0.05f, 0.05f)),
            Lifetime = lifetime,
            MaxLifetime = lifetime,
            Size = RandomRange(0.02f, 0.04f),
            Gravity = 0f,
            Color = VoltiteSparkColor,
            Cell = 0,
            IsAnimated = true,
        });
    }

    public void SpawnVoltiteDustParticle(Vector3 position, Vector3? color = null)
    {
        if (mSmokeParticles.Count >= MAX_PARTICLES)
            return;

        float lifetime = RandomRange(0.4f, 1.0f);
        mSmokeParticles.Add(new SmokeParticle()
        {
            Pos = position,
            Vel = new Vector3(0f, RandomRange(0.1f, 0.25f), 0f),
            Lifetime = lifetime,
            MaxLifetime = lifetime,
            Size = RandomRange(0.03f, 0.05f),
            Gravity = 0f,
            Color = color ?? VoltiteSparkColor,
            Cell = 0,
            IsAnimated = true,
        });
    }

    public void Update(float deltaTime, World world)
    {
        StepDebris(mParticles, deltaTime, world);
        StepDebris(mItemParticles, deltaTime, world);
    }

    private static void StepDebris(List<BlockParticle> particles, float deltaTime, World world)
    {
        for (int i = particles.Count - 1; i >= 0; i--)
        {
            var p = particles[i];

            bool inWater =
                world.GetBlock((int)MathF.Floor(p.Pos.X), (int)MathF.Floor(p.Pos.Y), (int)MathF.Floor(p.Pos.Z)) ==
                BlockType.Water;
            float gravity = inWater ? p.Gravity * 0.15f : p.Gravity;

            p.Vel.Y -= gravity * deltaTime;

            if (inWater)
                p.Vel *= MathF.Pow(0.6f, deltaTime * 20f);

            var newPos = p.Pos + p.Vel * deltaTime;

            int bx = (int)MathF.Floor(newPos.X);
            int by = (int)MathF.Floor(newPos.Y);
            int bz = (int)MathF.Floor(newPos.Z);
            var blockAtNew = world.GetBlock(bx, by, bz);

            if (blockAtNew != BlockType.Air && blockAtNew != BlockType.Water)
                p.Vel = Vector3.Zero;
            else
                p.Pos = newPos;

            p.Lifetime -= deltaTime;

            if (p.Lifetime <= 0)
            {
                // Swap remove; particle order doesn't matter
                particles[i] = particles[particles.Count - 1];
                particles.RemoveAt(particles.Count - 1);
            }
            else
                particles[i] = p;
        }
    }

    /// <summary>Moves billboards by their kind: rising smoke, falling droplets, still flames, portal sweeps.</summary>
    public void UpdateSmoke(float deltaTime, World world)
    {
        for (int i = mSmokeParticles.Count - 1; i >= 0; i--)
        {
            var p = mSmokeParticles[i];
            float age = 1f - p.Lifetime / p.MaxLifetime;

            if (p.Converges)
            {
                p.Pos = p.Origin + p.Vel * (1f + age - 2f * age * age) + new Vector3(0f, 1f - age, 0f);
            }
            else
            {
                p.Pos += p.Vel * deltaTime;
                if (p.Gravity > 0f)
                {
                    p.Vel.Y -= p.Gravity * deltaTime;
                    p.Vel *= MathF.Pow(p.Drag > 0f ? p.Drag : 0.98f, deltaTime * TICKS_PER_SECOND);
                }
                else if (!p.HasNoDrift)
                {
                    p.Vel.Y += 0.004f * TICKS_PER_SECOND * TICKS_PER_SECOND * deltaTime;
                    p.Vel *= MathF.Pow(p.Drag > 0f ? p.Drag : 0.96f, deltaTime * TICKS_PER_SECOND);
                }
                else if (p.Drag > 0f)
                    p.Vel *= MathF.Pow(p.Drag, deltaTime * TICKS_PER_SECOND);
            }

            if (p.Trails && mRandom.NextSingle() < deltaTime * TICKS_PER_SECOND && mRandom.NextSingle() > age)
            {
                AddSmoke(p.Pos, p.Vel);
            }

            p.Lifetime -= deltaTime;

            if (p.Lifetime <= 0 || (p.Gravity > 0f && HasLanded(world, p.Pos)) ||
                (p.IsWaterOnly &&
                 world.GetBlock((int)MathF.Floor(p.Pos.X), (int)MathF.Floor(p.Pos.Y), (int)MathF.Floor(p.Pos.Z)) !=
                 BlockType.Water))
            {
                mSmokeParticles[i] = mSmokeParticles[mSmokeParticles.Count - 1];
                mSmokeParticles.RemoveAt(mSmokeParticles.Count - 1);
            }
            else
                mSmokeParticles[i] = p;
        }
    }

    private static bool HasLanded(World world, Vector3 pos)
    {
        var block = world.GetBlock((int)MathF.Floor(pos.X), (int)MathF.Floor(pos.Y), (int)MathF.Floor(pos.Z));
        if (BlockRegistry.IsFluid(block))
            return BlockFluid.ContainsPoint(world, block, pos);
        return BlockRegistry.IsSolid(block);
    }

    public void Render(Matrix4x4 view, Matrix4x4 projection, Texture worldTexture, Texture itemTexture)
    {
        DrawDebris(mParticles, view, projection, worldTexture);
        DrawDebris(mItemParticles, view, projection, itemTexture);
    }

    /// <summary>Uploads debris instances and draws them in one instanced call; quads are scaled and moved, not billboarded.</summary>
    private void DrawDebris(List<BlockParticle> particles, Matrix4x4 view, Matrix4x4 projection, Texture texture)
    {
        if (particles.Count == 0)
            return;

        int renderCount = Math.Min(particles.Count, MAX_PARTICLES);

        for (int i = 0; i < renderCount; i++)
        {
            var p = particles[i];
            mInstanceBuffer[i] = new InstanceData()
            {
                ModelMatrix = Matrix4x4.CreateScale(p.Size) * Matrix4x4.CreateTranslation(p.Pos),
                UVRegion = new Vector4(p.UvOffset.X, p.UvOffset.Y, p.UvSize.X, p.UvSize.Y),
                Tint = p.Tint
            };
        }

        var gl = GlContext.Gl;
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mInstanceVbo);
        gl.BufferSubData<InstanceData>(BufferTargetARB.ArrayBuffer, 0,
            mInstanceBuffer.AsSpan(0, renderCount));

        mShader.Use();
        mShader.SetMatrix4("view", view);
        mShader.SetMatrix4("projection", projection);
        mShader.SetInt("blockTexture", 0);
        SetFog(mShader);

        texture.Use(TextureUnit.Texture0);

        gl.Enable(EnableCap.Blend);
        gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        gl.BindVertexArray(mVao);
        gl.DrawArraysInstanced(PrimitiveType.Triangles, 0, QUAD_VERTEX_COUNT, (uint)renderCount);
        gl.BindVertexArray(0);

        gl.Disable(EnableCap.Blend);
    }

    /// <summary>Uploads billboard instances (matrix, alpha, colour, cell) and draws them in one instanced call.</summary>
    public void RenderSmoke(Matrix4x4 view, Matrix4x4 projection, Texture particleTexture)
    {
        if (mSmokeParticles.Count == 0)
            return;

        int renderCount = Math.Min(mSmokeParticles.Count, MAX_PARTICLES);

        for (int i = 0; i < renderCount; i++)
        {
            var p = mSmokeParticles[i];
            mSmokeInstanceBuffer[i] = new SmokeInstanceData()
            {
                ModelMatrix = Matrix4x4.CreateScale(DrawSize(p)) * Matrix4x4.CreateTranslation(p.Pos),
                Alpha = 1f,
                Color = p.Color,
                UVRegion = CellUv(CellFor(p))
            };
        }

        var gl = GlContext.Gl;
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mSmokeInstanceVbo);
        gl.BufferSubData<SmokeInstanceData>(BufferTargetARB.ArrayBuffer, 0,
            mSmokeInstanceBuffer.AsSpan(0, renderCount));

        mSmokeShader.Use();
        mSmokeShader.SetMatrix4("view", view);
        mSmokeShader.SetMatrix4("projection", projection);
        mSmokeShader.SetInt("particleTexture", 0);
        SetFog(mSmokeShader);
        particleTexture.Use(TextureUnit.Texture0);

        gl.Enable(EnableCap.Blend);
        gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        gl.BindVertexArray(mSmokeVao);
        gl.DrawArraysInstanced(PrimitiveType.Triangles, 0, QUAD_VERTEX_COUNT, (uint)renderCount);
        gl.BindVertexArray(0);

        gl.Disable(EnableCap.Blend);
    }

    private float RandomRange(float min, float max) => (float)mRandom.NextDouble() * (max - min) + min;

    public void Dispose()
    {
        var gl = GlContext.Gl;
        gl.DeleteVertexArray(mVao);
        gl.DeleteBuffer(mVbo);
        gl.DeleteBuffer(mInstanceVbo);
        mShader?.Dispose();

        gl.DeleteVertexArray(mSmokeVao);
        gl.DeleteBuffer(mSmokeInstanceVbo);
        mSmokeShader?.Dispose();
    }

    private static float DrawSize(in SmokeParticle p)
    {
        if (!p.Shrinks)
            return p.Size;

        float age = 1f - p.Lifetime / p.MaxLifetime;
        return p.Size * (1f - age * age * 0.5f);
    }

    private static int CellFor(in SmokeParticle p)
    {
        if (!p.IsAnimated)
            return p.Cell;

        float age = 1f - p.Lifetime / p.MaxLifetime;
        return p.Cell + Math.Clamp(7 - (int)(age * 8f), 0, 7);
    }

    /// <summary>Texture flips images on load, so v is measured from the bottom while cells count from the top</summary>
    private static Vector4 CellUv(int cell)
    {
        const float SIZE = 1f / 16f;
        int col = cell % 16, rowFromTop = cell / 16;
        return new Vector4(col * SIZE, 1f - (rowFromTop + 1) * SIZE, SIZE, SIZE);
    }

    public void SpawnFlameParticle(Vector3 position)
    {
        if (mSmokeParticles.Count >= MAX_PARTICLES)
            return;

        float lifetime = RandomParticleLifetime(extraTicks: 4);
        mSmokeParticles.Add(new SmokeParticle()
        {
            Pos = position,
            Vel = Vector3.Zero,
            Lifetime = lifetime,
            MaxLifetime = lifetime,
            Size = RandomParticleSize(),
            Color = Vector3.One,
            Cell = 48,
            HasNoDrift = true,
            Shrinks = true,
        });
    }

    private void AddPuff(Vector3 pos, Vector3 vel, Vector3 color, float size, float lifetime)
    {
        if (mSmokeParticles.Count >= MAX_PARTICLES)
            return;

        mSmokeParticles.Add(new SmokeParticle()
        {
            Pos = pos,
            Vel = vel,
            Lifetime = lifetime,
            MaxLifetime = lifetime,
            Size = size,
            Gravity = 0f,
            Color = color
        });
    }

    private static readonly Vector3 PuffColor = new(0.85f, 0.85f, 0.85f);

    public void SpawnDeathPuff(Vector3 feet, float width, float height)
    {
        for (int i = 0; i < 20; i++)
        {
            var at = feet + new Vector3(RandomRange(-width, width) * 0.5f, RandomRange(0f, height),
                RandomRange(-width, width) * 0.5f);
            AddPuff(at, new Vector3(RandomRange(-0.4f, 0.4f), RandomRange(0f, 0.4f), RandomRange(-0.4f, 0.4f)),
                PuffColor, RandomRange(0.1f, 0.2f), RandomRange(0.4f, 0.8f));
        }
    }

    private void AddSmoke(Vector3 at, Vector3 vel)
    {
        if (mSmokeParticles.Count >= MAX_PARTICLES)
            return;

        float lifetime = RandomParticleLifetime();
        mSmokeParticles.Add(new SmokeParticle()
        {
            Pos = at,
            Vel = RandomParticleKick() * .1f + vel,
            Lifetime = lifetime,
            MaxLifetime = lifetime,
            Size = RandomParticleSize() * .75f,
            Color = new Vector3(RandomRange(0f, .3f)),
            Cell = 0,
            IsAnimated = true,
        });
    }

    public void SpawnExplosionPuffs(Vector3 center, int radius)
    {
        int count = 8 + radius * 8;
        for (int i = 0; i < count && mSmokeParticles.Count < MAX_PARTICLES; i++)
        {
            Vector3 dir =
                Vector3.Normalize(new Vector3(RandomRange(-1f, 1f), RandomRange(-1f, 1f), RandomRange(-1f, 1f)) +
                                  new Vector3(0f, 0.001f, 0f));
            float lifetime = ((int)(16.0 / (mRandom.NextDouble() * .8 + .2)) + 2) * TickSystem.TICK_DURATION;
            float shade = RandomRange(0.7f, 1f);
            mSmokeParticles.Add(new SmokeParticle()
            {
                Pos = center + dir * RandomRange(0f, radius),
                Vel = dir * RandomRange(1f, 4f),
                Lifetime = lifetime,
                MaxLifetime = lifetime,
                Size = .2f * (mRandom.NextSingle() * mRandom.NextSingle() * 6f + 1f),
                Color = new Vector3(shade),
                Cell = 0,
                IsAnimated = true,
                Drag = 0.9f
            });
        }
    }

    public void SpawnTameParticles(Vector3 at, bool tamed)
    {
        for (int i = 0; i < 7; i++)
        {
            var pos = at + new Vector3(RandomRange(-0.5f, 0.5f), RandomRange(0.5f, 1.2f), RandomRange(-0.5f, 0.5f));
            if (!tamed)
            {
                AddSmoke(pos, Vector3.Zero);
                continue;
            }

            if (mSmokeParticles.Count >= MAX_PARTICLES)
                return;

            float lifetime = 16 * TickSystem.TICK_DURATION;
            mSmokeParticles.Add(new SmokeParticle()
            {
                Pos = pos,
                Vel = new Vector3(0f, 0.1f * TICKS_PER_SECOND, 0f),
                Lifetime = lifetime,
                MaxLifetime = lifetime,
                Size = RandomParticleSize() * 1.5f,
                Color = Vector3.One,
                Cell = 80,
                HasNoDrift = true,
                Drag = 0.86f,
            });
        }
    }

    public void SpawnPortalParticle(Vector3 blockPos, bool runsAlongX)
    {
        if (mSmokeParticles.Count >= MAX_PARTICLES)
            return;

        int bx = (int)MathF.Floor(blockPos.X), by = (int)MathF.Floor(blockPos.Y), bz = (int)MathF.Floor(blockPos.Z);
        var origin = blockPos + new Vector3(mRandom.NextSingle(), mRandom.NextSingle(), mRandom.NextSingle());
        var offset =
            new Vector3(mRandom.NextSingle() - 0.5f, mRandom.NextSingle() - 0.5f, mRandom.NextSingle() - 0.5f) * 0.5f;
        int side = mRandom.Next(2) * 2 - 1;

        if (runsAlongX)
        {
            origin.Z = bz + 0.5f + 0.25f * side;
            offset.Z = mRandom.NextSingle() * 2f * side;
        }
        else
        {
            origin.X = bx + .5f + .25f * side;
            offset.X = mRandom.NextSingle() * 2f * side;
        }

        float shade = mRandom.NextSingle() * .6f + .4f;
        float lifetime = (mRandom.Next(10) + 40) * TickSystem.TICK_DURATION;
        mSmokeParticles.Add(new SmokeParticle()
        {
            Pos = origin + offset + Vector3.UnitY,
            Vel = offset,
            Origin = origin,
            Converges = true,
            Lifetime = lifetime,
            MaxLifetime = lifetime,
            Size = 0.2f * (mRandom.NextSingle() * 0.2f + 0.5f),
            Color = new Vector3(shade, 0.25f * shade, 0.12f * shade),
            Cell = mRandom.Next(8),
        });
    }

    public void SpawnLavaSpark(Vector3 blockPos)
    {
        if (mSmokeParticles.Count >= MAX_PARTICLES)
            return;

        var kick = RandomParticleKick();
        float lifetime = ((int)(16.0 / (mRandom.NextDouble() * 0.5 + 0.2))) * TickSystem.TICK_DURATION;
        mSmokeParticles.Add(new SmokeParticle()
        {
            Pos = blockPos + new Vector3(mRandom.NextSingle(), 1f, mRandom.NextSingle()),
            Vel = new Vector3(kick.X * 0.8f, (mRandom.NextSingle() * 0.4f + 0.05f) * TICKS_PER_SECOND, kick.Z * 0.8f),
            Lifetime = lifetime,
            MaxLifetime = lifetime,
            Size = RandomParticleSize() * (mRandom.NextSingle() * 2f + 0.2f),
            Gravity = 0.03f * TICKS_PER_SECOND * TICKS_PER_SECOND,
            Drag = 0.999f,
            Color = Vector3.One,
            Cell = 49,
            Shrinks = true,
            Trails = true,
        });
    }

    public void SpawnNoteParticle(Vector3 blockPos, int note)
    {
        if(mSmokeParticles.Count >= MAX_PARTICLES)
            return;

        float t = note / 24f;
        var color = new Vector3(
            MathF.Sin(t * MathF.Tau) * .65f + .35f,
            MathF.Sin((t + 1f / 3f) * MathF.Tau) * .65f + .35f,
            MathF.Sin((t + 2f / 3f) * MathF.Tau) * .65f + .35f);
        float lifetime = 6 * TickSystem.TICK_DURATION;
        mSmokeParticles.Add(new SmokeParticle()
        {
            Pos = blockPos + new Vector3(0.5f, 1.2f, 0.5f),
            Vel = new Vector3(0f, 0.2f * TICKS_PER_SECOND, 0f),
            Lifetime = lifetime,
            MaxLifetime = lifetime,
            Size = RandomParticleSize() * 1.5f,
            Color = color,
            Cell = 64,
            HasNoDrift = true,
            Drag = 0.66f,
        });
    }

    public void SpawnBubbles(Vector3 at, int count)
    {
        for (int i = 0; i < count && mSmokeParticles.Count < MAX_PARTICLES; i++)
        {
            float lifetime = RandomParticleLifetime();
            mSmokeParticles.Add(new SmokeParticle()
            {
                Pos = at + new Vector3(mRandom.NextSingle() - mRandom.NextSingle(), mRandom.NextSingle() - mRandom.NextSingle(), mRandom.NextSingle() - mRandom.NextSingle()),
                Vel = new Vector3(RandomRange(-.4f, .4f), RandomRange(-.4f, .4f), RandomRange(-.4f, .4f)),
                Lifetime = lifetime,
                MaxLifetime = lifetime,
                Size = RandomParticleSize() * (mRandom.NextSingle() * .6f + .2f),
                Color = Vector3.One,
                Cell = 32,
                Drag = .85f,
                IsWaterOnly = true,
            });
        }
    }

    private static void SetFog(Shader shader)
    {
        shader.SetFloat("fogStart", Entity.FogStart);
        shader.SetFloat("fogEnd", Entity.FogEnd);
        shader.SetVector3("fogColor", Entity.FogColor);
    }
}