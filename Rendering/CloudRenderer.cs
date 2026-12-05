using Silk.NET.OpenGL;

using DCI.Core;
using DCI.Terrain;

namespace DCI.Rendering;

/// <summary>Draws the clouds: a scrolling flat plane on Fast, solid 3D boxes on Fancy.</summary>
public class CloudRenderer : IDisposable
{
    private const float CLOUD_PLANE_RADIIUS = 512f;
    private const float SCROLL_SPEED = 0.06f;

    private const float CELL = 16f;
    private const float THICKNESS = 4f;
    private const int FANCY_FLOATS = 4;

    private Shader mShader;
    private Texture mCloudTexture;
    private uint mVAO;
    private uint mVBO;
    private float mCloudOffsetX;

    private Shader mFancyShader = null!;
    private bool[] mCells = [];
    private int mGridW, mGridH;
    private uint mFancyVao, mFancyVbo;
    private int mFancyVertexCount;
    private int mBuiltCellX = int.MinValue, mBuiltCellZ = int.MinValue, mBuiltRadius = -1;
    private readonly List<float> mFancyScratch = new();

    public void Init()
    {
        mShader = new Shader(File.ReadAllText("Shaders/CloudVert.glsl"), File.ReadAllText("Shaders/CloudFrag.glsl"));
        mCloudTexture = Texture.LoadFromFile("Resources/clouds.png", true);
        BuildMesh();

        mFancyShader = new Shader(File.ReadAllText("Shaders/Cloud3DVert.glsl"),
            File.ReadAllText("Shaders/Cloud3DFrag.glsl"));
        LoadCells();

        var gl = GlContext.Gl;
        mFancyVao = gl.GenVertexArray();
        mFancyVbo = gl.GenBuffer();
        gl.BindVertexArray(mFancyVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mFancyVbo);
        uint stride = FANCY_FLOATS * sizeof(float);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, stride, 0);
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(1, 1, GLEnum.Float, false, stride, 3 * sizeof(float));
        gl.BindVertexArray(0);
    }

    private void LoadCells()
    {
        var image = Texture.Decode("Resources/clouds.png");
        mGridW = image.Width;
        mGridH = image.Height;
        mCells = new bool[mGridW * mGridH];
        for (int i = 0; i < mCells.Length; i++)
        {
            mCells[i] = image.Data[i * 4 + 3] >= 26;
        }
    }

    public void ReloadCells()
    {
        LoadCells();
        mBuiltRadius = -1;
    }

    private bool IsCloud(int cx, int cz)
    {
        int x = ((cx % mGridW) + mGridW) % mGridW;
        int z = ((cz % mGridH) + mGridH) % mGridH;
        return mCells[z * mGridW + x];
    }

    /// <summary>Height and scroll come from shader uniforms, not the vertices</summary>
    private void BuildMesh()
    {
        float r = CLOUD_PLANE_RADIIUS;
        float[] vertices =
        [
            -r, 0f, -r,
            -r, 0f, +r,
            +r, 0f, +r,
            +r, 0f, +r,
            +r, 0f, -r,
            -r, 0f, -r,

            -r, 0f, -r,
            +r, 0f, -r,
            +r, 0f, +r,
            +r, 0f, +r,
            -r, 0f, +r,
            -r, 0f, -r,
        ];

        var gl = GlContext.Gl;
        mVAO = gl.GenVertexArray();
        mVBO = gl.GenBuffer();
        gl.BindVertexArray(mVAO);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVBO);
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, vertices, BufferUsageARB.StaticDraw);

        // No UVs; the shader derives them from world position so the texture scrolls
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, (uint)(3 * sizeof(float)), 0);
        gl.BindVertexArray(0);
    }

    public void Tick()
    {
        mCloudOffsetX += 1.0f;
    }

    public void ResetOffset()
    {
        mCloudOffsetX = 0.0f;
    }

    public void Render(Vector3 playerPos, WorldGenSettings settings, float dayFactor, float partialTick, Vector3 fogColor, float fogDist, Matrix4x4 view, Matrix4x4 proj)
    {
        float uvScrollU = (mCloudOffsetX + partialTick) * SCROLL_SPEED;

        float brightRG = dayFactor * .9f + .1f;
        float brightB = dayFactor * .85f + .15f;

        Vector3 modColor = new Vector3(
            settings.CloudColor.X * brightRG,
            settings.CloudColor.Y * brightRG,
            settings.CloudColor.Z * brightB
        );

        if (GameSettings.UseFancyGraphics)
        {
            RenderFancy(playerPos, settings, uvScrollU, modColor, fogColor, fogDist, view, proj);
            return;
        }

        var gl = GlContext.Gl;
        gl.DepthMask(false);
        gl.Disable(EnableCap.CullFace);

        mShader.Use();
        mShader.SetMatrix4("view", view);
        mShader.SetMatrix4("projection", proj);
        mShader.SetVector3("playerPos", playerPos);
        mShader.SetFloat("cloudPlaneY", settings.CloudHeight);
        mShader.SetFloat("uvScrollU", uvScrollU);
        mShader.SetVector3("cloudColor", modColor);
        mShader.SetInt("cloudTexture", 0);

        mShader.SetVector3("fogColor", fogColor);
        mShader.SetFloat("fogStart", fogDist * GameRenderer.FOG_START);
        mShader.SetFloat("fogEnd", fogDist * GameRenderer.FOG_END);

        gl.ActiveTexture(TextureUnit.Texture0);
        gl.BindTexture(TextureTarget.Texture2D, mCloudTexture.Handle);

        gl.BindVertexArray(mVAO);
        gl.DrawArrays(PrimitiveType.Triangles, 0, 12);
        gl.BindVertexArray(0);

        gl.DepthMask(true);
        gl.Enable(EnableCap.CullFace);
    }

    private void RenderFancy(Vector3 playerPos, WorldGenSettings settings, float scroll, Vector3 color,
        Vector3 fogColor, float fogDist, Matrix4x4 view, Matrix4x4 proj)
    {
        int cellX = (int)MathF.Floor((playerPos.X + scroll) / CELL);
        int cellZ = (int)MathF.Floor(playerPos.Z / CELL);
        int radius = (int)MathF.Ceiling(fogDist / CELL) + 1;

        if (cellX != mBuiltCellX || cellZ != mBuiltCellZ || radius != mBuiltRadius)
        {
            BuildFancyMesh(cellX, cellZ, radius);
        }

        if (mFancyVertexCount == 0)
            return;

        var gl = GlContext.Gl;
        gl.Disable(EnableCap.CullFace);

        mFancyShader.Use();
        mFancyShader.SetMatrix4("view", view);
        mFancyShader.SetMatrix4("projection", proj);
        mFancyShader.SetVector3("playerPos", playerPos);
        mFancyShader.SetVector3("origin",
            new Vector3((cellX - radius) * CELL - scroll, settings.CloudHeight, (cellZ - radius) * CELL));
        mFancyShader.SetVector3("cloudColor", color);
        mFancyShader.SetVector3("fogColor", fogColor);
        mFancyShader.SetFloat("fogStart", fogDist * GameRenderer.FOG_START);
        mFancyShader.SetFloat("fogEnd", fogDist * GameRenderer.FOG_END);

        gl.BindVertexArray(mFancyVao);
        gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)mFancyVertexCount);
        gl.BindVertexArray(0);

        gl.Enable(EnableCap.CullFace);
    }

    private void BuildFancyMesh(int cellX, int cellZ, int radius)
    {
        mBuiltCellX = cellX;
        mBuiltCellZ = cellZ;
        mBuiltRadius = radius;
        mFancyScratch.Clear();

        int size = radius * 2 + 1;
        for (int i = 0; i < size; i++)
        {
            for (int k = 0; k < size; k++)
            {
                int cx = cellX - radius + i, cz = cellZ - radius + k;
                if (!IsCloud(cx, cz))
                    continue;

                float x0 = i * CELL, x1 = x0 + CELL, z0 = k * CELL, z1 = z0 + CELL;

                Quad(x0, THICKNESS, z0, x1, THICKNESS, z0, x1, THICKNESS, z1, x0, THICKNESS, z1, 1.0f);
                Quad(x0, 0f, z0, x0, 0f, z1, x1, 0f, z1, x1, 0f, z0, 0.7f);

                if (!IsCloud(cx - 1, cz))
                    Quad(x0, 0f, z0, x0, THICKNESS, z0, x0, THICKNESS, z1, x0, 0f, z1, 0.9f);
                if (!IsCloud(cx + 1, cz))
                    Quad(x1, 0f, z0, x1, 0f, z1, x1, THICKNESS, z1, x1, THICKNESS, z0, 0.9f);
                if (!IsCloud(cx, cz - 1))
                    Quad(x0, 0f, z0, x1, 0f, z0, x1, THICKNESS, z0, x0, THICKNESS, z0, 0.8f);
                if (!IsCloud(cx, cz + 1))
                    Quad(x0, 0f, z1, x0, THICKNESS, z1, x1, THICKNESS, z1, x1, 0f, z1, 0.8f);
            }
        }

        var gl = GlContext.Gl;
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mFancyVbo);
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, mFancyScratch.ToArray(), BufferUsageARB.DynamicDraw);
        mFancyVertexCount = mFancyScratch.Count / FANCY_FLOATS;
    }

    private void Quad(float ax, float ay, float az, float bx, float by, float bz, float cx, float cy, float cz,
        float dx, float dy, float dz, float shade)
    {
        Vertex(ax, ay, az, shade);
        Vertex(bx, by, bz, shade);
        Vertex(cx, cy, cz, shade);
        Vertex(ax, ay, az, shade);
        Vertex(cx, cy, cz, shade);
        Vertex(dx, dy, dz, shade);
    }

    private void Vertex(float x, float y, float z, float shade)
    {
        mFancyScratch.Add(x);
        mFancyScratch.Add(y);
        mFancyScratch.Add(z);
        mFancyScratch.Add(shade);
    }

    public void Dispose()
    {
        var gl = GlContext.Gl;
        gl.DeleteVertexArray(mVAO);
        gl.DeleteBuffer(mVBO);
        gl.DeleteVertexArray(mFancyVao);
        gl.DeleteBuffer(mFancyVbo);
        mShader.Dispose();
        mFancyShader.Dispose();
        mCloudTexture.Dispose();
    }
}
