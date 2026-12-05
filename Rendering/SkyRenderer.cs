using Silk.NET.OpenGL;
using DCI.Core;
using DCI.GameEntity;
using DCI.Terrain;

namespace DCI.Rendering;

/// <summary>Draws the sky dome, sun, moon and stars.</summary>
public class SkyRenderer : IDisposable
{
    const float SKY_DOME_Y = Chunk.HEIGHT + 10f;
    const float SKY_DOME_RADIUS = 2048f;
    const float SUN_HALF_SIZE = 30f;
    const float MOON_HALF_SIZE = 20f;
    const float CELESTIAL_DIST = 100f;
    const int STAR_COUNT = 500;
    const long STAR_SEED = 10842L;

    private Shader mSkyShader;
    private Shader mCelestialShader;
    private Shader mStarShader;

    private Shader mSunriseShader;
    private uint mSunriseVao, mSunriseVbo;
    private const int SUNRISE_SEGMENT = 16;
    private readonly float[] mSunriseVerts = new float[(SUNRISE_SEGMENT + 2) * 7];

    private uint mSkyVao, mSkyVbo;
    private uint mSunVao, mSunVbo;
    private uint mMoonVao, mMoonVbo;
    private uint mStarVao, mStarVbo;
    private int mStarVertexCount = STAR_COUNT * 6;
    private Texture mSunTex;
    private Texture mMoonTex;

    public void Init()
    {
        mSkyShader = new Shader(File.ReadAllText("Shaders/Skybox/SkyVert.glsl"),
            File.ReadAllText("Shaders/Skybox/SkyFrag.glsl"));
        mCelestialShader = new Shader(File.ReadAllText("Shaders/Skybox/CelestialVert.glsl"),
            File.ReadAllText("Shaders/Skybox/CelestialFrag.glsl"));
        mStarShader = new Shader(File.ReadAllText("Shaders/Skybox/StarVert.glsl"),
            File.ReadAllText("Shaders/Skybox/StarFrag.glsl"));

        mSunriseShader = new Shader(File.ReadAllText("Shaders/Skybox/SunriseVert.glsl"),
            File.ReadAllText("Shaders/Skybox/SunriseFrag.glsl"));

        mSunTex = Texture.LoadFromFile("Resources/sun.png");
        mMoonTex = Texture.LoadFromFile("Resources/moon.png");

        BuildSkyDome();
        BuildSunQuad();
        BuildMoonQuad();
        BuildSunriseFan();
        BuildStars();
    }

    /// <summary>One flat quad; the sky shaders recenter it on the player and tint it by view angle so it reads as a dome</summary>
    private void BuildSkyDome()
    {
        float[] vertices =
        {
            -SKY_DOME_RADIUS, SKY_DOME_Y, -SKY_DOME_RADIUS,
            -SKY_DOME_RADIUS, SKY_DOME_Y, SKY_DOME_RADIUS,
            SKY_DOME_RADIUS, SKY_DOME_Y, SKY_DOME_RADIUS,
            SKY_DOME_RADIUS, SKY_DOME_Y, SKY_DOME_RADIUS,
            SKY_DOME_RADIUS, SKY_DOME_Y, -SKY_DOME_RADIUS,
            -SKY_DOME_RADIUS, SKY_DOME_Y, -SKY_DOME_RADIUS
        };

        var gl = GlContext.Gl;
        mSkyVao = gl.GenVertexArray();
        mSkyVbo = gl.GenBuffer();

        gl.BindVertexArray(mSkyVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mSkyVbo);
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, vertices, BufferUsageARB.StaticDraw);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, (uint)(3 * sizeof(float)), 0);
        gl.BindVertexArray(0);
    }

    private void BuildSunQuad()
    {
        float[] vertices =
        {
            -SUN_HALF_SIZE, CELESTIAL_DIST, +SUN_HALF_SIZE, 0.0f, 0.0f,
            +SUN_HALF_SIZE, CELESTIAL_DIST, +SUN_HALF_SIZE, 1.0f, 0.0f,
            +SUN_HALF_SIZE, CELESTIAL_DIST, -SUN_HALF_SIZE, 1.0f, 1.0f,
            +SUN_HALF_SIZE, CELESTIAL_DIST, -SUN_HALF_SIZE, 1.0f, 1.0f,
            -SUN_HALF_SIZE, CELESTIAL_DIST, -SUN_HALF_SIZE, 0.0f, 1.0f,
            -SUN_HALF_SIZE, CELESTIAL_DIST, +SUN_HALF_SIZE, 0.0f, 0.0f,
        };

        var gl = GlContext.Gl;
        mSunVao = gl.GenVertexArray();
        mSunVbo = gl.GenBuffer();
        gl.BindVertexArray(mSunVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mSunVbo);
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, vertices, BufferUsageARB.StaticDraw);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, (uint)(5 * sizeof(float)), 0);
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(1, 2, GLEnum.Float, false, (uint)(5 * sizeof(float)), (nint)(3 * sizeof(float)));
        gl.BindVertexArray(0);
    }

    private void BuildMoonQuad()
    {
        float[] vertices =
        {
            -MOON_HALF_SIZE, -CELESTIAL_DIST, +MOON_HALF_SIZE, 1.0f, 1.0f,
            +MOON_HALF_SIZE, -CELESTIAL_DIST, +MOON_HALF_SIZE, 0.0f, 1.0f,
            +MOON_HALF_SIZE, -CELESTIAL_DIST, -MOON_HALF_SIZE, 0.0f, 0.0f,
            +MOON_HALF_SIZE, -CELESTIAL_DIST, -MOON_HALF_SIZE, 0.0f, 0.0f,
            -MOON_HALF_SIZE, -CELESTIAL_DIST, -MOON_HALF_SIZE, 1.0f, 0.0f,
            -MOON_HALF_SIZE, -CELESTIAL_DIST, +MOON_HALF_SIZE, 1.0f, 1.0f,
        };

        var gl = GlContext.Gl;
        mMoonVao = gl.GenVertexArray();
        mMoonVbo = gl.GenBuffer();
        gl.BindVertexArray(mMoonVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mMoonVbo);
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, vertices, BufferUsageARB.StaticDraw);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, (uint)(5 * sizeof(float)), 0);
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(1, 2, GLEnum.Float, false, (uint)(5 * sizeof(float)), (nint)(3 * sizeof(float)));
        gl.BindVertexArray(0);
    }

    private unsafe void BuildSunriseFan()
    {
        var gl = GlContext.Gl;
        mSunriseVao = gl.GenVertexArray();
        mSunriseVbo = gl.GenBuffer();
        gl.BindVertexArray(mSunriseVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mSunriseVbo);
        gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(mSunriseVerts.Length * sizeof(float)), null, BufferUsageARB.DynamicDraw);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, 7 * sizeof(float), (void*)0);
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(1, 4, GLEnum.Float, false, 7 * sizeof(float), (void*)(3 * sizeof(float)));
        gl.BindVertexArray(0);
    }

    private static Vector4? SunriseColor(float celestialAngle)
    {
        const float WIDTH = .4f;
        float c = MathF.Cos(celestialAngle * MathF.PI * 2f);
        if (c < -WIDTH || c > WIDTH)
            return null;

        float f = c / WIDTH * .5f + .5f;
        float alpha = 1f - (1f - MathF.Sin(f * MathF.PI)) * .99f;
        return new Vector4(f * .3f + .7f, f * f * .7f + .2f, .2f, alpha * alpha);
    }

    private unsafe void DrawSunrise(Vector4 color, bool sunrise, Vector3 playerPos, Matrix4x4 view, Matrix4x4 proj)
    {
        float side = sunrise ? -1f : 1f;
        int i = 0;

        void Put(float x, float y, float z, float a)
        {
            mSunriseVerts[i++] = x; mSunriseVerts[i++] = y; mSunriseVerts[i++] = z * side;
            mSunriseVerts[i++] = color.X; mSunriseVerts[i++] = color.Y; mSunriseVerts[i++] = color.Z; mSunriseVerts[i++] = a;
        }
        
        Put(0f, 0f, 100f, color.W);
        for (int j = 0; j <= SUNRISE_SEGMENT; j++)
        {
            float t = j * MathF.PI * 2f / SUNRISE_SEGMENT;
            Put(MathF.Sin(t) * 120f, MathF.Cos(t) * 40f * color.W, MathF.Cos(t) * 120f, 0f);
        }

        var gl = GlContext.Gl;
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mSunriseVbo);
        fixed(float* p = mSunriseVerts)
        {
            gl.BufferSubData(BufferTargetARB.ArrayBuffer, 0, (nuint)(mSunriseVerts.Length * sizeof(float)), p);
        }
        
        mSunriseShader.Use();
        mSunriseShader.SetMatrix4("mvp", Matrix4x4.CreateTranslation(playerPos) * view * proj);
        gl.BindVertexArray(mSunriseVao);
        gl.DrawArrays(PrimitiveType.TriangleFan, 0, SUNRISE_SEGMENT + 2);
        gl.BindVertexArray(0);
    }

    /// <summary>Random Euler rotations scatter the star quads roughly evenly over a sphere</summary>
    private void BuildStars()
    {
        var rng = new Random((int)STAR_SEED);

        float[] allVerts = new float[STAR_COUNT * 6 * 3];
        int idx = 0;

        for (int i = 0; i < STAR_COUNT; i++)
        {
            float rx = (float)rng.NextDouble() * 360f;
            float ry = (float)rng.NextDouble() * 360f;
            float rz = (float)rng.NextDouble() * 360f;
            float size = .25f + (float)rng.NextDouble() * .25f;

            Matrix4x4 rot = Matrix4x4.CreateRotationX(float.DegreesToRadians(rx)) *
                            Matrix4x4.CreateRotationY(float.DegreesToRadians(ry)) *
                            Matrix4x4.CreateRotationZ(float.DegreesToRadians(rz));

            Vector3[] corners =
            {
                new Vector3(-size, -CELESTIAL_DIST, size),
                new Vector3(size, -CELESTIAL_DIST, size),
                new Vector3(size, -CELESTIAL_DIST, -size),
                new Vector3(-size, -CELESTIAL_DIST, -size),
            };

            for (int c = 0; c < 4; c++)
            {
                corners[c] = Vector3.Transform(corners[c], rot);
            }

            int[] order = { 0, 1, 2, 0, 2, 3 };
            foreach (int ci in order)
            {
                allVerts[idx++] = corners[ci].X;
                allVerts[idx++] = corners[ci].Y;
                allVerts[idx++] = corners[ci].Z;
            }
        }

        var gl = GlContext.Gl;
        mStarVao = gl.GenVertexArray();
        mStarVbo = gl.GenBuffer();
        gl.BindVertexArray(mStarVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mStarVbo);
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, allVerts, BufferUsageARB.StaticDraw);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, (uint)(3 * sizeof(float)), 0);
        gl.BindVertexArray(0);
        mStarVertexCount = STAR_COUNT * 6;
    }

    private static readonly Vector3 StormGray = new(.35f, .37f, .40f);

    /// <summary>Draws the sky dome, sun, moon, and stars. Must run before opaque terrain since it disables depth writes.</summary>
    public void Render(Vector3 playerPos, float mTimeOfDay, WorldGenSettings settings, float dayFactor,
        float stormBlend, Matrix4x4 view, Matrix4x4 proj)
    {
        float celestialAngle = DayCycle.CelestialAngle(mTimeOfDay);

        Vector3 skyColor = LightningBoltEntity.FlashSky(Vector3.Lerp(settings.DaySkyColor * dayFactor, StormGray, stormBlend));

        float cosAngle = MathF.Cos(celestialAngle * MathF.PI * 2f);
        float t = Math.Clamp(1.0f - (cosAngle * 2.0f + .75f), 0f, 1f);
        float starBrightness = t * t * .5f * (1f - stormBlend);

        float angleDeg = celestialAngle * 360f;
        float angleRad = float.DegreesToRadians(angleDeg);

        Matrix4x4 celestialModel = Matrix4x4.CreateRotationX(angleRad) * Matrix4x4.CreateTranslation(playerPos);
        Matrix4x4 celestialMVP = celestialModel * view * proj;

        var gl = GlContext.Gl;
        gl.DepthMask(false);
        gl.Disable(EnableCap.CullFace);

        mSkyShader.Use();
        mSkyShader.SetMatrix4("view", view);
        mSkyShader.SetMatrix4("projection", proj);
        mSkyShader.SetVector3("playerPos", playerPos);
        mSkyShader.SetVector3("skyColor", skyColor);

        gl.BindVertexArray(mSkyVao);
        gl.DrawArrays(PrimitiveType.Triangles, 0, 6);
        gl.BindVertexArray(0);

        if (settings.IsNether)
        {
            gl.Enable(EnableCap.CullFace);
            gl.DepthMask(true);
            return;
        }

        if (settings.Theme == WorldTheme.Normal && SunriseColor(celestialAngle) is { } glow)
        {
            gl.Enable(EnableCap.Blend);
            gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            DrawSunrise(glow with { W = glow.W * (1f - stormBlend)}, celestialAngle > .5f, playerPos, view, proj);
        }

        gl.Enable(EnableCap.Blend);
        gl.BlendFunc(BlendingFactor.One, BlendingFactor.One);

        mCelestialShader.Use();
        mCelestialShader.SetMatrix4("celestialMVP", celestialMVP);
        mCelestialShader.SetInt("celestialTex", 0);
        mCelestialShader.SetFloat("brightness", dayFactor * (1f - stormBlend * .8f));

        gl.ActiveTexture(TextureUnit.Texture0);
        gl.BindTexture(TextureTarget.Texture2D, mSunTex.Handle);
        gl.BindVertexArray(mSunVao);
        gl.DrawArrays(PrimitiveType.Triangles, 0, 6);
        gl.BindVertexArray(0);

        mCelestialShader.SetFloat("brightness", 1f - stormBlend);
        gl.BindTexture(TextureTarget.Texture2D, mMoonTex.Handle);
        gl.BindVertexArray(mMoonVao);
        gl.DrawArrays(PrimitiveType.Triangles, 0, 6);
        gl.BindVertexArray(0);

        gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        mStarShader.Use();
        mStarShader.SetMatrix4("celestialMVP", celestialMVP);
        mStarShader.SetFloat("starBrightness", starBrightness);

        gl.BindVertexArray(mStarVao);
        gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)mStarVertexCount);
        gl.BindVertexArray(0);

        gl.Disable(EnableCap.Blend);
        gl.Enable(EnableCap.CullFace);
        gl.DepthMask(true);
    }

    public void Dispose()
    {
        var gl = GlContext.Gl;
        gl.DeleteVertexArray(mSkyVao);
        gl.DeleteBuffer(mSkyVbo);
        gl.DeleteVertexArray(mSunVao);
        gl.DeleteBuffer(mSunVbo);
        gl.DeleteVertexArray(mMoonVao);
        gl.DeleteBuffer(mMoonVbo);
        gl.DeleteVertexArray(mStarVao);
        gl.DeleteBuffer(mStarVbo);
        mSkyShader.Dispose();
        mCelestialShader.Dispose();
        mStarShader.Dispose();
        mSunriseShader.Dispose();
        gl.DeleteVertexArray(mSunriseVao);
        gl.DeleteBuffer(mSunriseVbo);
        mSunTex.Dispose();
        mMoonTex.Dispose();
    }
}