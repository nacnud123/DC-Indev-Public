using Silk.NET.OpenGL;

using DCI.GameEntity;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Utils;

namespace DCI.Rendering;

/// <summary>Prerenders an isometric 3D icon for every inventory block into offscreen textures for ImGui.</summary>
public class BlockIconRenderer : IDisposable
{
    private const int ICON_SIZE = 64;

    private const string VERT_SHADER = "Shaders/BlockIconVert.glsl";
    private const string FRAG_SHADER = "Shaders/BlockIconFrag.glsl";

    private const float SHADE_TOP    = 1.0f;
    private const float SHADE_BOTTOM = 0.5f;
    private const float SHADE_FRONT  = 0.8f;
    private const float SHADE_BACK   = 0.8f;
    private const float SHADE_RIGHT  = 0.7f;
    private const float SHADE_LEFT   = 0.7f;

    private readonly Dictionary<(BlockType Type, byte Metadata), uint> mIconTextures = new();
    private Shader mShader = null!;
    private uint mVao, mVbo;
    private Texture mWorldTexture = null!, mItemTexture = null!;
    private bool mIsDisposed;

    /// <summary>Must run once after the world texture atlas loads, before GetIcon is called</summary>
    public void Init(Texture worldTexture, Texture itemTexture)
    {
        var gl = GlContext.Gl;

        mShader = new Shader(File.ReadAllText(VERT_SHADER), File.ReadAllText(FRAG_SHADER));

        mVao = gl.GenVertexArray();
        mVbo = gl.GenBuffer();
        gl.BindVertexArray(mVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVbo);
        // position(3) + uv(2) + shade(1)
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, (uint)(6 * sizeof(float)), 0);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(1, 2, GLEnum.Float, false, (uint)(6 * sizeof(float)), (nint)(3 * sizeof(float)));
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(2, 1, GLEnum.Float, false, (uint)(6 * sizeof(float)), (nint)(5 * sizeof(float)));
        gl.EnableVertexAttribArray(2);
        gl.BindVertexArray(0);

        mWorldTexture = worldTexture;
        mItemTexture = itemTexture;
        BakeIcons();
    }

    public void Rebake()
    {
        var gl = GlContext.Gl;
        foreach (var tex in mIconTextures.Values)
        {
            gl.DeleteTexture(tex);
        }
        mIconTextures.Clear();
        BakeIcons();
    }

    private void BakeIcons()
    {
        var gl = GlContext.Gl;
        var worldTexture = mWorldTexture;
        var itemTexture = mItemTexture;

        // One shared depth renderbuffer reused for every icon; only the color attachment changes per block
        uint fbo = gl.GenFramebuffer();
        uint depthRbo = gl.GenRenderbuffer();
        gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, depthRbo);
        gl.RenderbufferStorage(RenderbufferTarget.Renderbuffer, InternalFormat.DepthComponent24, ICON_SIZE, ICON_SIZE);

        // Save/restore caller's FBO/viewport/program so this offscreen batch doesn't disturb the main renderer's state
        gl.GetInteger(GetPName.DrawFramebufferBinding, out int prevFbo);
        int[] viewport = new int[4];
        unsafe
        {
            fixed (int* pv = viewport)
            {
                gl.GetInteger(GetPName.Viewport, pv);
            }
        }
        gl.GetInteger(GetPName.CurrentProgram, out int prevProgram);

        gl.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);
        gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment,
            RenderbufferTarget.Renderbuffer, depthRbo);

        var mvp = BuildMvp();
        var flatMvp = Matrix4x4.Identity;

        foreach (var block in BlockRegistry.GetAll())
        {
            if (!block.ShowInInventory) continue;

            bool useItemIcon = block.UsesItemAtlas;
            bool isCube = !useItemIcon && HeldBlockShape.IsBoxShaped(block);

            // Wool is a tinted greyscale mask, so one icon is baked per colour
            byte[] metadataValues = block.Type switch
            {
                BlockType.Wool => Enum.GetValues<Sheep.WoolColor>().Select(c => (byte)c).ToArray(),
                BlockType.Wood or BlockType.Leaves or BlockType.Sapling => Enum.GetValues<TreeShape>().Select(t => (byte)t).ToArray(),
                _ => [0],
            };

            foreach (byte metadata in metadataValues)
            {
                BakeIcon(gl, block, metadata, isCube, useItemIcon, mvp, flatMvp, worldTexture, itemTexture);
            }
        }

        gl.BindFramebuffer(FramebufferTarget.Framebuffer, (uint)prevFbo);
        gl.Viewport(viewport[0], viewport[1], (uint)viewport[2], (uint)viewport[3]);
        gl.UseProgram((uint)prevProgram);
        gl.Enable(EnableCap.CullFace);
        gl.Disable(EnableCap.Blend);

        gl.DeleteRenderbuffer(depthRbo);
        gl.DeleteFramebuffer(fbo);
    }

    private void BakeIcon(GL gl, Block block, byte metadata, bool isCube, bool useItemIcon,
        Matrix4x4 mvp, Matrix4x4 flatMvp, Texture worldTexture, Texture itemTexture)
    {
        {
            Vector3 tint = HeldBlockShape.Tint(block.Type, metadata);

            uint colorTex = gl.GenTexture();
            gl.BindTexture(TextureTarget.Texture2D, colorTex);
            unsafe
            {
                gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, ICON_SIZE, ICON_SIZE, 0,
                    PixelFormat.Rgba, PixelType.UnsignedByte, null);
            }
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);

            gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
                TextureTarget.Texture2D, colorTex, 0);

            gl.Viewport(0, 0, ICON_SIZE, ICON_SIZE);
            gl.ClearColor(0f, 0f, 0f, 0f);
            gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
            gl.Enable(EnableCap.DepthTest);
            // Culling off: simpler than getting winding correct for every icon shape (cubes, stairs, flipped stair half, sprites)
            gl.Disable(EnableCap.CullFace);
            gl.Enable(EnableCap.Blend);
            gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

            mShader.Use();

            (useItemIcon ? itemTexture : worldTexture).Use(TextureUnit.Texture0);
            mShader.SetInt("tex", 0);
            mShader.SetVector3("tint", tint);

            float[] vertices;
            if (isCube)
            {
                mShader.SetMatrix4("mvp", mvp);
                vertices = BuildCubeMesh(block, metadata);
            }
            else if (!useItemIcon && block.RenderType == RenderingType.Stair)
            {
                mShader.SetMatrix4("mvp", mvp);
                vertices = BuildStairMesh(block);
            }
            else if (!useItemIcon && block.Type == BlockType.Fence)
            {
                mShader.SetMatrix4("mvp", mvp);
                vertices = BuildFenceMesh();
            }
            else
            {
                mShader.SetMatrix4("mvp", flatMvp);
                vertices = BuildFlatSprite(block.GetIconTexture(metadata));
            }

            gl.BindVertexArray(mVao);
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVbo);
            gl.BufferData<float>(BufferTargetARB.ArrayBuffer, vertices, BufferUsageARB.DynamicDraw);
            gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)(vertices.Length / 6));

            gl.BindVertexArray(0);

            mIconTextures[(block.Type, metadata)] = colorTex;
        }
    }

    public IntPtr GetIcon(BlockType type, byte metadata = 0)
    {
        if (mIconTextures.TryGetValue((type, metadata), out uint handle))
            return new IntPtr(handle);

        // Other blocks are only baked at metadata 0, which every metadata falls back to
        if (type != BlockType.Wool && mIconTextures.TryGetValue((type, (byte)0), out uint fallback))
            return new IntPtr(fallback);

        return IntPtr.Zero;
    }

    private static Matrix4x4 BuildMvp()
    {
        float orthoSize = 1.1f;
        var projection = Matrix4x4.CreateOrthographic(orthoSize * 2f, orthoSize * 2f, 0.1f, 10f);
        var translate  = Matrix4x4.CreateTranslation(-0.5f, -0.5f, -0.5f);
        var rotationX  = Matrix4x4.CreateRotationX(float.DegreesToRadians(-30f));
        var rotationY  = Matrix4x4.CreateRotationY(float.DegreesToRadians(45f));
        var view       = Matrix4x4.CreateLookAt(new Vector3(0, 0, 5), Vector3.Zero, Vector3.UnitY);
        var model      = translate * rotationY * rotationX;
        return model * view * projection;
    }

    private static float[] BuildFlatSprite(TextureCoords tex)
    {
        var vertices = new List<float>();
        float shade = 1.0f;
        AddQuad(vertices,
            new Vector3(-1, -1, 0), new Vector3(-1, 1, 0),
            new Vector3(1, 1, 0), new Vector3(1, -1, 0),
            tex, shade);
        return vertices.ToArray();
    }

    private static float[] BuildCubeMesh(Block block, byte metadata)
    {
        var min = block.BoundsMin;
        var max = block.BoundsMax;

        var vertices = new List<float>();

        if (block.Type == BlockType.Cactus)
        {
            foreach (var (faces, fMin, fMax) in HeldBlockShape.CactusFaces)
                AddBox(vertices, fMin, fMax, block.BottomTextureCoords, block.TopTextureCoords, block.FrontTextureCoords,
                    block.BackTextureCoords, block.RightTextureCoords, block.LeftTextureCoords, faces);
            return vertices.ToArray();
        }

        var f = HeldBlockShape.FaceTextures(block, metadata);
        AddBox(vertices, min, max, f.Bottom, f.Top, f.Front, f.Back, f.Right, f.Left);

        return vertices.ToArray();
    }

    private static float[] BuildStairMesh(Block block)
    {
        var min = block.BoundsMin;
        var max = block.BoundsMax;

        var vertices = new List<float>();

        var b0min = new Vector3(min.X, min.Y, min.Z);
        var b0max = new Vector3(max.X, min.Y + 0.5f * (max.Y - min.Y), max.Z);
        AddBox(vertices, b0min, b0max,
            block.TopTextureCoords, block.BottomTextureCoords,
            block.FrontTextureCoords, block.BackTextureCoords,
            block.RightTextureCoords, block.LeftTextureCoords);

        var b1min = new Vector3(min.X, min.Y + 0.5f * (max.Y - min.Y), min.Z + 0.5f * (max.Z - min.Z));
        var b1max = new Vector3(max.X, max.Y, max.Z);
        AddBox(vertices, b1min, b1max,
            block.TopTextureCoords, block.BottomTextureCoords,
            block.FrontTextureCoords, block.BackTextureCoords,
            block.RightTextureCoords, block.LeftTextureCoords);

        float centerY = 0.5f;
        float centerZ = 0.5f;
        for (int i = 0; i < vertices.Count; i += 6)
        {
            vertices[i + 1] = 2f * centerY - vertices[i + 1];
            vertices[i + 2] = 2f * centerZ - vertices[i + 2];
        }

        return vertices.ToArray();
    }

    private static float[] BuildFenceMesh()
    {
        var vertices = new List<float>();

        var postTex = UvHelper.FromPartialTile(4, 2, 0, 0, 4, 4);
        var railTex = UvHelper.FromPartialTile(4, 2, 0, 4, 6, 2);

        const float PX0 = 6f / 16f, PX1 = 10f / 16f, RAIL_H = 2f / 16f;

        AddBox(vertices, new Vector3(PX0, 0f, PX0), new Vector3(PX1, 1f, PX1),
            postTex, postTex, postTex, postTex, postTex, postTex);

        AddBox(vertices, new Vector3(PX1, 6f / 16f, PX0), new Vector3(1f, 6f / 16f + RAIL_H, PX1),
            railTex, railTex, railTex, railTex, railTex, railTex);
        AddBox(vertices, new Vector3(PX1, 12f / 16f, PX0), new Vector3(1f, 12f / 16f + RAIL_H, PX1),
            railTex, railTex, railTex, railTex, railTex, railTex);

        AddBox(vertices, new Vector3(PX0, 6f / 16f, PX1), new Vector3(PX1, 6f / 16f + RAIL_H, 1f),
            railTex, railTex, railTex, railTex, railTex, railTex);
        AddBox(vertices, new Vector3(PX0, 12f / 16f, PX1), new Vector3(PX1, 12f / 16f + RAIL_H, 1f),
            railTex, railTex, railTex, railTex, railTex, railTex);

        return vertices.ToArray();
    }

    public static void AddBox(List<float> vertices, Vector3 min, Vector3 max,
        TextureCoords top, TextureCoords bottom,
        TextureCoords front, TextureCoords back,
        TextureCoords right, TextureCoords left, int faces = HeldBlockShape.ALL)
    {
        if ((faces & HeldBlockShape.TOP) != 0)
        {
            AddQuad(vertices,
                new Vector3(min.X, max.Y, min.Z), new Vector3(max.X, max.Y, min.Z),
                new Vector3(max.X, max.Y, max.Z), new Vector3(min.X, max.Y, max.Z),
                top, SHADE_TOP);
        }

        if ((faces & HeldBlockShape.BOTTOM) != 0)
        {
            AddQuad(vertices,
                new Vector3(min.X, min.Y, max.Z), new Vector3(max.X, min.Y, max.Z),
                new Vector3(max.X, min.Y, min.Z), new Vector3(min.X, min.Y, min.Z),
                bottom, SHADE_BOTTOM);
        }

        if ((faces & HeldBlockShape.FRONT) != 0)
        {
            AddQuad(vertices,
                new Vector3(min.X, min.Y, max.Z), new Vector3(min.X, max.Y, max.Z),
                new Vector3(max.X, max.Y, max.Z), new Vector3(max.X, min.Y, max.Z),
                front, SHADE_FRONT);
        }

        if ((faces & HeldBlockShape.BACK) != 0)
        {
            AddQuad(vertices,
                new Vector3(max.X, min.Y, min.Z), new Vector3(max.X, max.Y, min.Z),
                new Vector3(min.X, max.Y, min.Z), new Vector3(min.X, min.Y, min.Z),
                back, SHADE_BACK);
        }

        if ((faces & HeldBlockShape.RIGHT) != 0)
        {
            AddQuad(vertices,
                new Vector3(max.X, min.Y, max.Z), new Vector3(max.X, max.Y, max.Z),
                new Vector3(max.X, max.Y, min.Z), new Vector3(max.X, min.Y, min.Z),
                right, SHADE_RIGHT);
        }

        if ((faces & HeldBlockShape.LEFT) != 0)
        {
            AddQuad(vertices,
                new Vector3(min.X, min.Y, min.Z), new Vector3(min.X, max.Y, min.Z),
                new Vector3(min.X, max.Y, max.Z), new Vector3(min.X, min.Y, max.Z),
                left, SHADE_LEFT);
        }
    }

    private static void AddQuad(List<float> vertices,
        Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3,
        TextureCoords tex, float shade)
    {
        float u0 = tex.TopLeft.X, v0t = tex.TopLeft.Y;
        float u1 = tex.BottomRight.X, v1t = tex.BottomRight.Y;

        AddVertex(vertices, v0, u0, v1t, shade);
        AddVertex(vertices, v1, u0, v0t, shade);
        AddVertex(vertices, v2, u1, v0t, shade);

        AddVertex(vertices, v0, u0, v1t, shade);
        AddVertex(vertices, v2, u1, v0t, shade);
        AddVertex(vertices, v3, u1, v1t, shade);
    }

    private static void AddVertex(List<float> vertices, Vector3 pos, float u, float v, float shade)
    {
        vertices.Add(pos.X);
        vertices.Add(pos.Y);
        vertices.Add(pos.Z);
        vertices.Add(u);
        vertices.Add(v);
        vertices.Add(shade);
    }

    public void Dispose()
    {
        if (mIsDisposed) return;
        mIsDisposed = true;

        var gl = GlContext.Gl;
        foreach (var tex in mIconTextures.Values)
        {
            gl.DeleteTexture(tex);
        }
        mIconTextures.Clear();

        if (mVbo != 0)
        {
            gl.DeleteBuffer(mVbo);
        }
        if (mVao != 0)
        {
            gl.DeleteVertexArray(mVao);
        }
        mShader?.Dispose();
    }
}
