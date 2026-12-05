using Silk.NET.OpenGL;
using DCI.Core;
using DCI.GameEntity;
using DCI.Particles;
using DCI.Terrain;

namespace DCI.Rendering;

public class WeatherRenderer : IDisposable
{
    private const int GRID_RADIUS = 8;
    private const float FALL_SPEED = 1f / 0.46f;
    private const float TOP_OFFSET = 24f;

    private const float SNOW_FALL_SPEED = 1f / 25.6f;
    private const float SNOW_SWAY_AMOUNT = 0.4f;
    private const float SNOW_SWAY_FREQ = 0.3f;

    private const float SPLASH_RATE_PER_SEC = 2f;

    private const float EDGE_FADE_START = 0.7f;

    private Shader mShader = null!;
    private Texture mRainTexture = null!;
    private Texture mSnowTexture = null!;
    private uint mVAO, mVBO;
    private float mScrollY;
    private readonly Random mRandom = new();

    public int LastColumnsChecked { get; private set; }
    public int LastColumnsDrawn { get; private set; }
    public int LastPrecipMisses { get; private set; }
    public int LastRoofedMisses { get; private set; }

    public void Init()
    {
        mShader = new Shader(File.ReadAllText("Shaders/WeatherVert.glsl"), File.ReadAllText("Shaders/WeatherFrag.glsl"));
        mRainTexture = Texture.LoadFromFile("Resources/Weather/rain.png", true);
        mSnowTexture = Texture.LoadFromFile("Resources/Weather/snow.png", true);
        BuildMesh();
    }

    private void BuildMesh()
    {
        float[] vertices =
        [
            -0.5f, 0f, 0f,  0f, 0f,
            0.5f, 0f, 0f,  1f, 0f,
            0.5f, 1f, 0f,  1f, 1f,
            0.5f, 1f, 0f,  1f, 1f,
            -0.5f, 1f, 0f,  0f, 1f,
            -0.5f, 0f, 0f,  0f, 0f,
        ];

        var gl = GlContext.Gl;
        mVAO = gl.GenVertexArray();
        mVBO = gl.GenBuffer();
        gl.BindVertexArray(mVAO);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVBO);
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, vertices, BufferUsageARB.StaticDraw);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, (uint)(5 * sizeof(float)), 0);
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(1, 2, GLEnum.Float, false, (uint)(5 * sizeof(float)), (nint)(3 * sizeof(float)));
        gl.BindVertexArray(0);
    }

    public void Tick(float dt) => mScrollY += dt;

    public void Render(World world, Vector3 playerPos, Vector3 cameraRight, float stormBlend, float dayFactor, ParticleSystem particles, float dt, Matrix4x4 view, Matrix4x4 proj)
    {
        LastColumnsChecked = LastColumnsDrawn = LastPrecipMisses = LastRoofedMisses = 0;

        if(stormBlend <= 0f)
            return;

        int px = (int)MathF.Floor(playerPos.X), pz = (int)MathF.Floor(playerPos.Z);

        var gl = GlContext.Gl;
        gl.DepthMask(false);
        gl.Disable(EnableCap.CullFace);
        gl.Enable(EnableCap.Blend);
        gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        mShader.Use();
        mShader.SetMatrix4("view", view);
        mShader.SetMatrix4("projection", proj);
        mShader.SetVector3("cameraRight", cameraRight);
        mShader.SetInt("weatherTexture", 0);
        mShader.SetFloat("fogStart", Entity.FogStart);
        mShader.SetFloat("fogEnd", Entity.FogEnd);
        mShader.SetVector3("fogColor", Entity.FogColor);
        gl.ActiveTexture(TextureUnit.Texture0);

        gl.BindVertexArray(mVAO);

        for (int dx = -GRID_RADIUS; dx <= GRID_RADIUS; dx++)
        {
            for (int dz = -GRID_RADIUS; dz <= GRID_RADIUS; dz++)
            {
                int wx = px + dx, wz = pz + dz;
                LastColumnsChecked++;

                if (!WeatherSystem.IsPrecipAt(world, wx, wz))
                {
                    LastPrecipMisses++;
                    continue;
                }

                int surfaceY = TopSkyExposedY(world, wx, wz);
                if (surfaceY < 0)
                {
                    LastRoofedMisses++;
                    continue;
                }

                float dist = MathF.Sqrt(dx * dx + dz * dz);
                float distFactor = 1f - Math.Clamp(
                    (dist - GRID_RADIUS * EDGE_FADE_START) / (GRID_RADIUS * (1f - EDGE_FADE_START)), 0f, 1f);

                int skyLight = world.GetSkyLight(wx, surfaceY, wz);
                int blockLight = world.GetBlockLight(wx, surfaceY, wz);
                float lightFactor = Math.Max(blockLight, skyLight * dayFactor) / 15f;

                float columnOpacity = stormBlend * distFactor * lightFactor;
                if (columnOpacity <= 0.01f)
                    continue;

                bool snowing = WeatherSystem.IsSnowingAt(world, wx, wz);
                gl.BindTexture(TextureTarget.Texture2D, (snowing ? mSnowTexture : mRainTexture).Handle);

                float fallSpeed = snowing ? SNOW_FALL_SPEED : FALL_SPEED;

                float swayX = 0f, swayZ = 0f;
                if (snowing)
                {
                    float phase = (wx * 928371 ^ wz * 128371) & 0xFFF;
                    swayX = MathF.Sin(mScrollY * SNOW_SWAY_FREQ + phase) * SNOW_SWAY_AMOUNT;
                    swayZ = MathF.Cos(mScrollY * SNOW_SWAY_FREQ * 0.7f + phase) * SNOW_SWAY_AMOUNT;
                }

                mShader.SetFloat("opacity", columnOpacity);
                mShader.SetFloat("scrollY", mScrollY * fallSpeed);
                mShader.SetVector3("columnOrigin", new Vector3(wx + 0.5f + swayX, surfaceY, wz + 0.5f + swayZ));
                mShader.SetFloat("columnHeight", TOP_OFFSET);

                gl.DrawArrays(PrimitiveType.Triangles, 0, 6);
                LastColumnsDrawn++;

                if (!snowing && mRandom.NextDouble() < SPLASH_RATE_PER_SEC * dt * distFactor * lightFactor)
                {
                    var impactPos = new Vector3(wx + 0.5f, surfaceY, wz + 0.5f);
                    if (world.GetBlock(wx, surfaceY - 1, wz) == BlockType.Lava)
                    {
                        particles.SpawnSmokeParticle(impactPos);
                    }
                    else
                    {
                        particles.SpawnRainSplashParticle(impactPos);
                    }
                }
            }
        }

        gl.BindVertexArray(0);
        gl.Disable(EnableCap.Blend);
        gl.DepthMask(true);
        gl.Enable(EnableCap.CullFace);
    }

    private static int TopSkyExposedY(World world, int wx, int wz)
    {
        for (int y = Chunk.HEIGHT - 1; y >= 0; y--)
        {
            if (world.GetBlock(wx, y, wz) == BlockType.Air)
                continue;

            return world.GetSkyLight(wx, y + 1, wz) >= 15 ? y + 1 : -1;
        }

        return -1;
    }

    public void Dispose()
    {
        var gl = GlContext.Gl;
        gl.DeleteVertexArray(mVAO);
        gl.DeleteBuffer(mVBO);
        mShader.Dispose();
        mRainTexture.Dispose();
        mSnowTexture.Dispose();
    }
}