using Silk.NET.OpenGL;
using StbImageSharp;
using DCI.Core;
using DCI.GameEntity;
using DCI.Terrain;
using DCI.Utils;

namespace DCI.Rendering;

/// <summary>Wraps an EntityModel (an .obj mesh with its own texture) as an opaque handle.</summary>
internal sealed class ModelHandle : IRenderHandle
{
    public readonly EntityModel Model;
    public ModelHandle(EntityModel model) => Model = model;
    public void Dispose() => Model.Dispose();
}

/// <summary>Wraps a standalone <see cref="Texture"/> as an opaque handle.</summary>
internal sealed class TextureHandle : IRenderHandle
{
    public readonly Texture Texture;
    private readonly bool mIsOwned;

    public TextureHandle(Texture texture, bool owned)
    {
        Texture = texture;
        mIsOwned = owned;
    }

    /// <summary>Shared atlases (owned by Game) must not be deleted by a single entity releasing its handle</summary>
    public void Dispose()
    {
        if (mIsOwned)
        {
            Texture.Dispose();
        }
    }
}

/// <summary>An offscreen framebuffer (colour texture and depth buffer), shared by the inventory doll and F5 viewer.</summary>
internal sealed class RenderTargetHandle : IRenderHandle
{
    public readonly uint Fbo;
    public readonly uint DepthRbo;
    public readonly Texture ColorTexture;

    public RenderTargetHandle(uint fbo, uint depthRbo, Texture colorTexture)
    {
        Fbo = fbo;
        DepthRbo = depthRbo;
        ColorTexture = colorTexture;
    }

    public void Dispose()
    {
        var gl = GlContext.Gl;
        gl.DeleteFramebuffer(Fbo);
        gl.DeleteRenderbuffer(DepthRbo);
        ColorTexture.Dispose();
    }
}

/// <summary>A VAO and VBO built from an interleaved vertex array.</summary>
internal sealed class MeshHandle : IRenderHandle
{
    public readonly uint Vao;
    public readonly uint Vbo;
    public readonly int VertexCount;

    public MeshHandle(uint vao, uint vbo, int vertexCount)
    {
        Vao = vao;
        Vbo = vbo;
        VertexCount = vertexCount;
    }

    public void Dispose()
    {
        var gl = GlContext.Gl;
        gl.DeleteVertexArray(Vao);
        gl.DeleteBuffer(Vbo);
    }
}

/// <summary>The GL implementation of <see cref="IRenderBackend"/>; owns the shared entity shader and flame billboard.</summary>
public sealed class GlRenderBackend : IRenderBackend
{
    public static GlRenderBackend Active { get; } = new();

    private const int ENTITY_STRIDE = 8;

    private Shader? mEntityShader;

    private uint mFireVao, mFireVbo;
    private bool mIsFireReady;

    private Shader? mGlowShader;
    private uint mGlowVao, mGlowVbo;

    private int mSavedFbo;

    private int mSavedViewportX, mSavedViewportY, mSavedViewportW, mSavedViewportH;
    private readonly float[] mSavedClearColor = new float[4];

    private Texture? mWorldAtlas;
    private Texture? mItemAtlas;
    private TextureHandle? mWorldAtlasHandle;
    private TextureHandle? mItemAtlasHandle;

    private (byte[,] Alpha, int TilePixels)? mWorldAtlasAlpha;
    private (byte[,] Alpha, int TilePixels)? mItemAtlasAlpha;
    private (byte[] Rgba, int TilePixels, int AtlasTiles)? mWorldAtlasRgba;
    private (byte[] Rgba, int TilePixels, int AtlasTiles)? mItemAtlasRgba;

    public Shader EntityShader
    {
        get
        {
            mEntityShader ??= new Shader(
                File.ReadAllText("Shaders/EntityVertex.glsl"),
                File.ReadAllText("Shaders/EntityFragment.glsl"));
            return mEntityShader;
        }
    }

    public void SetAtlases(Texture worldAtlas, Texture itemAtlas)
    {
        mWorldAtlas = worldAtlas;
        mItemAtlas = itemAtlas;
        mWorldAtlasHandle = new TextureHandle(worldAtlas, owned: false);
        mItemAtlasHandle = new TextureHandle(itemAtlas, owned: false);
    }

    public IRenderHandle? LoadModel(string modelPath, string texturePath)
        => new ModelHandle(EntityModel.Load(modelPath, texturePath));

    public IRenderHandle[] LoadModelsWithMtl(string modelPath, string mtlPath)
        => EntityModel.LoadWithMtl(modelPath, mtlPath)
            .Select(m => (IRenderHandle)new ModelHandle(m))
            .ToArray();

    public IRenderHandle? LoadTexture(string path)
        => new TextureHandle(Texture.LoadFromFile(path), owned: true);

    public IRenderHandle? WorldAtlas => mWorldAtlasHandle;
    public IRenderHandle? ItemAtlas => mItemAtlasHandle;

    /// <summary>GL keeps no CPU copy of a texture, so this loads the PNG again for its alpha</summary>
    public (byte[,] Alpha, int TilePixels)? GetAtlasAlpha(bool itemAtlas)
    {
        if (itemAtlas)
            return mItemAtlasAlpha ??= LoadAtlasAlpha("Resources/Items.png");

        return mWorldAtlasAlpha ??= LoadAtlasAlpha("Resources/world.png");
    }

    public (byte[] Rgba, int TilePixels, int AtlasTiles)? GetAtlasRgba(bool itemAtlas)
    {
        if (itemAtlas)
            return mItemAtlasRgba ??= LoadAtlasRgba("Resources/Items.png");

        return mWorldAtlasRgba ??= LoadAtlasRgba("Resources/world.png");
    }

    /// <summary>Through the same pack and fallback as the GPU atlas, so the CPU copy never disagrees with what's drawn</summary>
    private static (byte[] Rgba, int TilePixels, int AtlasTiles) LoadAtlasRgba(string path)
    {
        var img = Texture.Decode(path, isAtlas: true);
        return (img.Data, img.Width / UvHelper.TILE_COUNT, UvHelper.TILE_COUNT);
    }

    /// <summary>Flipped like every other texture here, so rows match GetAtlasRgba and the atlas itself</summary>
    public (byte[] Rgba, int Width, int Height)? LoadImageRgba(string path)
    {
        if (!Assets.Exists(path))
            return null;

        var img = Texture.Decode(path);
        return (img.Data, img.Width, img.Height);
    }

    public void ForgetAtlasCopies()
    {
        mWorldAtlasAlpha = mItemAtlasAlpha = null;
        mWorldAtlasRgba = mItemAtlasRgba = null;
    }

    public unsafe void UpdateAtlasRegion(bool itemAtlas, int tileX, int tileY, byte[] rgba)
    {
        var atlas = itemAtlas ? mItemAtlas : mWorldAtlas;
        if (atlas == null)
            return;

        int tilePixels = atlas.Width / UvHelper.TILE_COUNT;
        int srcPixels = (int)MathF.Sqrt(rgba.Length / 4);
        if (srcPixels != tilePixels)
            rgba = ScaleNearest(rgba, srcPixels, tilePixels);

        var gl = GlContext.Gl;
        atlas.Use(TextureUnit.Texture0);
        fixed (byte* p = rgba)
        {
            gl.TexSubImage2D(TextureTarget.Texture2D, 0, tileX * tilePixels, tileY * tilePixels,
                (uint)tilePixels, (uint)tilePixels, PixelFormat.Rgba, PixelType.UnsignedByte, p);
        }
    }

    private static byte[] ScaleNearest(byte[] src, int from, int to)
    {
        var dst = new byte[to * to * 4];
        for (int y = 0; y < to; y++)
        {
            for (int x = 0; x < to; x++)
            {
                Array.Copy(src, ((y * from / to) * from + x * from / to) * 4, dst, (y * to + x) * 4, 4);
            }
        }

        return dst;
    }

    private static (byte[,] Alpha, int TilePixels) LoadAtlasAlpha(string path)
    {
        var img = Texture.Decode(path, isAtlas: true);

        var alpha = new byte[img.Width, img.Height];
        for (int row = 0; row < img.Height; row++)
        {
            for (int col = 0; col < img.Width; col++)
            {
                alpha[col, row] = img.Data[(row * img.Width + col) * 4 + 3];
            }
        }

        return (alpha, img.Width / UvHelper.TILE_COUNT);
    }

    public IRenderHandle? CreateMesh(float[] vertices, int vertexCount)
    {
        var gl = GlContext.Gl;
        uint vao = gl.GenVertexArray();
        uint vbo = gl.GenBuffer();

        gl.BindVertexArray(vao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, vbo);
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, vertices, BufferUsageARB.StaticDraw);

        uint stride = (uint)(ENTITY_STRIDE * sizeof(float));
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, stride, 0);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(1, 2, GLEnum.Float, false, stride, (nint)(3 * sizeof(float)));
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(2, 3, GLEnum.Float, false, stride, (nint)(5 * sizeof(float)));
        gl.EnableVertexAttribArray(2);
        gl.BindVertexArray(0);

        return new MeshHandle(vao, vbo, vertexCount);
    }

    public void BeginEntity(float hitFlash, float skyLight, float blockLight, float fog = 0f)
    {
        var shader = EntityShader;
        shader.Use();
        shader.SetVector2("uSnapGrid", PostEffects.SnapGrid);
        shader.SetInt("uAffine", PostEffects.UseAffine ? 1 : 0);
        shader.SetVector3("lightDir", Entity.LightDir);
        shader.SetFloat("ambientStrength", Entity.AmbientStrength);
        shader.SetFloat("uHurt", hitFlash);
        shader.SetFloat("uHitFlash", 0f);
        shader.SetVector3("uTint", Vector3.One);
        shader.SetFloat("uAlphaPass", 0f);
        shader.SetFloat("sunlightLevel", Entity.SunlightLevel);
        shader.SetFloat("skyLight", skyLight);
        shader.SetFloat("blockLight", blockLight);
        shader.SetFloat("uFog", fog);
        shader.SetVector3("uFogColor", Entity.FogColor);
    }

    public void SetFloat(string name, float value) => EntityShader.SetFloat(name, value);
    public void SetVector3(string name, Vector3 value) => EntityShader.SetVector3(name, value);
    public void SetMatrix4(string name, Matrix4x4 value) => EntityShader.SetMatrix4(name, value);

    public void DrawModel(IRenderHandle model, Matrix4x4 mvp)
    {
        if (model is not ModelHandle handle)
            return;

        EntityShader.SetMatrix4("mvp", mvp);
        handle.Model.Texture.Use(TextureUnit.Texture0);

        var gl = GlContext.Gl;
        gl.BindVertexArray(handle.Model.Vao);
        gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)handle.Model.VertexCount);
    }

    public void DrawModelTranslucent(IRenderHandle model, Matrix4x4 mvp)
    {
        var gl = GlContext.Gl;

        // Opaque texels write depth as usual, so the translucent pass is hidden behind them where they overlap
        EntityShader.SetFloat("uAlphaPass", 1f);
        DrawModel(model, mvp);

        // Translucent texels blend over whatever is behind and leave depth alone, so the inside still shows through
        bool blend = gl.IsEnabled(EnableCap.Blend);
        gl.Enable(EnableCap.Blend);
        gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        gl.DepthMask(false);
        EntityShader.SetFloat("uAlphaPass", 2f);
        DrawModel(model, mvp);

        gl.DepthMask(true);
        if (!blend)
        {
            gl.Disable(EnableCap.Blend);
        }
        EntityShader.SetFloat("uAlphaPass", 0f);
    }

    public void DrawMesh(IRenderHandle mesh, IRenderHandle? texture, Matrix4x4 mvp, bool doubleSided = false)
    {
        if (mesh is not MeshHandle handle)
            return;

        EntityShader.SetMatrix4("mvp", mvp);
        if (texture is TextureHandle tex)
        {
            tex.Texture.Use(TextureUnit.Texture0);
        }

        var gl = GlContext.Gl;
        if (doubleSided)
        {
            gl.Disable(EnableCap.CullFace);
        }

        gl.BindVertexArray(handle.Vao);
        gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)handle.VertexCount);

        if (doubleSided)
        {
            gl.Enable(EnableCap.CullFace);
        }
    }

    public void DrawFireBillboard(Matrix4x4 mvp)
    {
        EnsureFireVao();

        EntityShader.SetMatrix4("mvp", mvp);
        mWorldAtlas?.Use(TextureUnit.Texture0);

        var gl = GlContext.Gl;
        gl.BindVertexArray(mFireVao);
        gl.DrawArrays(PrimitiveType.Triangles, 0, 6);
    }

    private void EnsureFireVao()
    {
        if (mIsFireReady)
            return;

        var fireUv = UvHelper.FromTileCoords(2, 9);
        float u0 = fireUv.TopLeft.X, v0 = fireUv.TopLeft.Y;
        float u1 = fireUv.BottomRight.X, v1 = fireUv.BottomRight.Y;

        float[] verts =
        {
            -0.5f, 0f, 0f, u0, v0, 0f, 0f, 1f,
            0.5f, 0f, 0f, u1, v0, 0f, 0f, 1f,
            0.5f, 1f, 0f, u1, v1, 0f, 0f, 1f,

            -0.5f, 0f, 0f, u0, v0, 0f, 0f, 1f,
            0.5f, 1f, 0f, u1, v1, 0f, 0f, 1f,
            -0.5f, 1f, 0f, u0, v1, 0f, 0f, 1f,
        };

        var gl = GlContext.Gl;
        mFireVao = gl.GenVertexArray();
        mFireVbo = gl.GenBuffer();
        gl.BindVertexArray(mFireVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mFireVbo);
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, verts, BufferUsageARB.StaticDraw);

        uint stride = (uint)(ENTITY_STRIDE * sizeof(float));
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, stride, 0);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(1, 2, GLEnum.Float, false, stride, (nint)(3 * sizeof(float)));
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(2, 3, GLEnum.Float, false, stride, (nint)(5 * sizeof(float)));
        gl.EnableVertexAttribArray(2);
        gl.BindVertexArray(0);

        mIsFireReady = true;
    }
    
    public unsafe void UploadChunkMesh(ref uint vao, ref uint vbo, ref bool initialized, List<ChunkVertex> vertices)
    {
        var gl = GlContext.Gl;
        if (!initialized)
        {
            vao = gl.GenVertexArray();
            vbo = gl.GenBuffer();
            initialized = true;
        }

        gl.BindVertexArray(vao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, vbo);
        gl.BufferData<ChunkVertex>(BufferTargetARB.ArrayBuffer,
            System.Runtime.InteropServices.CollectionsMarshal.AsSpan(vertices),
            BufferUsageARB.DynamicDraw);

        // Layout is ChunkVertex: position float3, uv ushort2, normal sbyte3, sky/shade/fluid byte4, block light byte3, tint byte3
        const uint stride = ChunkVertex.SIZE;
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, stride, (nint)0);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(3, 2, GLEnum.UnsignedShort, false, stride, (nint)12);
        gl.EnableVertexAttribArray(3);
        gl.VertexAttribPointer(2, 3, GLEnum.Byte, true, stride, (nint)16);
        gl.EnableVertexAttribArray(2);
        gl.VertexAttribPointer(1, 4, GLEnum.UnsignedByte, true, stride, (nint)20);
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(6, 4, GLEnum.UnsignedByte, true, stride, (nint)24);
        gl.EnableVertexAttribArray(6);
        gl.VertexAttribPointer(5, 3, GLEnum.UnsignedByte, true, stride, (nint)28);
        gl.EnableVertexAttribArray(5);

        gl.BindVertexArray(0);

    }

    public void DrawChunkMesh(uint vao, int vertexCount)
    {
        var gl = GlContext.Gl;
        gl.BindVertexArray(vao);
        gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)vertexCount);
        RenderDiag.DrawCalls++;
        RenderDiag.Vertices += vertexCount;
    }

    public void DeleteChunkMesh(uint vao, uint vbo)
    {
        var gl = GlContext.Gl;
        gl.DeleteVertexArray(vao);
        gl.DeleteBuffer(vbo);
    }


    public unsafe IRenderHandle CreateDynamicTexture(int width, int height)
    {
        var gl = GlContext.Gl;
        uint handle = gl.GenTexture();
        gl.ActiveTexture(TextureUnit.Texture0);
        gl.BindTexture(TextureTarget.Texture2D, handle);
        gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba, (uint)width, (uint)height, 0,
            PixelFormat.Rgba, PixelType.UnsignedByte, null);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.Nearest);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Nearest);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.ClampToEdge);
        return new TextureHandle(new Texture(handle, width, height), owned: true);
    }

    public unsafe void UpdateDynamicTexture(IRenderHandle handle, byte[] rgba)
    {
        if (handle is not TextureHandle th)
            return;

        var gl = GlContext.Gl;
        th.Texture.Use(TextureUnit.Texture0);
        fixed (byte* p = rgba)
        {
            gl.TexSubImage2D(TextureTarget.Texture2D, 0, 0, 0, (uint)th.Texture.Width, (uint)th.Texture.Height,
                PixelFormat.Rgba, PixelType.UnsignedByte, p);
        }
    }

    public unsafe IRenderHandle CreateRenderTarget(int width, int height)
    {
        var gl = GlContext.Gl;

        uint colorTex = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, colorTex);
        gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)width, (uint)height, 0,
            PixelFormat.Rgba, PixelType.UnsignedByte, null);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);

        uint depthRbo = gl.GenRenderbuffer();
        gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, depthRbo);
        gl.RenderbufferStorage(RenderbufferTarget.Renderbuffer, InternalFormat.DepthComponent24, (uint)width,
            (uint)height);

        uint fbo = gl.GenFramebuffer();
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);
        gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
            TextureTarget.Texture2D, colorTex, 0);
        gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment,
            RenderbufferTarget.Renderbuffer, depthRbo);
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);

        return new RenderTargetHandle(fbo, depthRbo, new Texture(colorTex, width, height));
    }

    public unsafe void BeginRenderTarget(IRenderHandle target)
    {
        if (target is not RenderTargetHandle rt)
            return;

        var gl = GlContext.Gl;
        gl.GetInteger(GetPName.DrawFramebufferBinding, out mSavedFbo);
        int[] viewport = new int[4];
        fixed (int* pv = viewport)
        {
            gl.GetInteger(GetPName.Viewport, pv);
        }

        mSavedViewportX = viewport[0];
        mSavedViewportY = viewport[1];
        mSavedViewportW = viewport[2];
        mSavedViewportH = viewport[3];

        gl.BindFramebuffer(FramebufferTarget.Framebuffer, rt.Fbo);
        gl.Viewport(0, 0, (uint)rt.ColorTexture.Width, (uint)rt.ColorTexture.Height);
        // The pass clears to transparent black
        fixed (float* pc = mSavedClearColor)
        {
            gl.GetFloat(GetPName.ColorClearValue, pc);
        }

        // Callers draw UI previews from inside the ImGui pass, so state it left behind (scissor, no depth) must not leak in
        gl.Disable(EnableCap.ScissorTest);
        gl.DepthMask(true);
        gl.ClearColor(0f, 0f, 0f, 0f);
        gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        gl.Enable(EnableCap.DepthTest);
    }

    public void EndRenderTarget()
    {
        var gl = GlContext.Gl;
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, (uint)mSavedFbo);
        gl.Viewport(mSavedViewportX, mSavedViewportY, (uint)mSavedViewportW, (uint)mSavedViewportH);
        gl.ClearColor(mSavedClearColor[0], mSavedClearColor[1], mSavedClearColor[2], mSavedClearColor[3]);
    }

    public unsafe void DrawGlow(float[] vertices, int vertexCount, Matrix4x4 mvp)
    {
        if (vertexCount == 0)
            return;

        var gl = GlContext.Gl;
        mGlowShader ??= new Shader(File.ReadAllText("Shaders/GlowVert.glsl"),
            File.ReadAllText("Shaders/GlowFrag.glsl"));

        if (mGlowVao == 0)
        {
            mGlowVao = gl.GenVertexArray();
            mGlowVbo = gl.GenBuffer();
            gl.BindVertexArray(mGlowVao);
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, mGlowVbo);
            gl.EnableVertexAttribArray(0);
            gl.VertexAttribPointer(0, 3, GLEnum.Float, false, 7 * sizeof(float), (void*)0);
            gl.EnableVertexAttribArray(1);
            gl.VertexAttribPointer(1, 4, GLEnum.Float, false, 7 * sizeof(float), (void*)(3 * sizeof(float)));
        }

        gl.BindVertexArray(mGlowVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mGlowVbo);
        fixed (float* p = vertices)
        {
            gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(vertexCount * 7 * sizeof(float)), p,
                BufferUsageARB.StreamDraw);
        }

        mGlowShader.Use();
        mGlowShader.SetMatrix4("mvp", mvp);

        bool blend = gl.IsEnabled(EnableCap.Blend), cull = gl.IsEnabled(EnableCap.CullFace);
        gl.Enable(EnableCap.Blend);
        gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.One);
        gl.Disable(EnableCap.CullFace);
        gl.DepthMask(false);

        gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)vertexCount);

        gl.DepthMask(true);
        gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        if (!blend)
        {
            gl.Disable(EnableCap.Blend);
        }
        if (cull)
        {
            gl.Enable(EnableCap.CullFace);
        }
        gl.BindVertexArray(0);
    }

    public void DisposeEntityShader()
    {
        mEntityShader?.Dispose();
        mEntityShader = null;

        if (mIsFireReady)
        {
            var gl = GlContext.Gl;
            gl.DeleteVertexArray(mFireVao);
            gl.DeleteBuffer(mFireVbo);
            mIsFireReady = false;
        }

        mGlowShader?.Dispose();
        mGlowShader = null;
        if (mGlowVao != 0)
        {
            GlContext.Gl.DeleteVertexArray(mGlowVao);
            GlContext.Gl.DeleteBuffer(mGlowVbo);
            mGlowVao = 0;
        }
    }
}