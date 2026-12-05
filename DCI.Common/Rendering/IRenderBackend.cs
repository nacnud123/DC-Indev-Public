using DCI.Terrain;

namespace DCI.Rendering;

/// <summary>An opaque GPU resource (model, mesh or texture); the client side type wraps GL handles.</summary>
public interface IRenderHandle : IDisposable
{
}

/// <summary>Every GPU operation shared code performs; Common decides what/where to draw, the client decides how.</summary>
public interface IRenderBackend
{
    IRenderHandle? LoadModel(string modelPath, string texturePath);

    IRenderHandle[] LoadModelsWithMtl(string modelPath, string mtlPath);

    IRenderHandle? CreateMesh(float[] vertices, int vertexCount);

    IRenderHandle? LoadTexture(string path);

    IRenderHandle? WorldAtlas { get; }

    IRenderHandle? ItemAtlas { get; }

    (byte[,] Alpha, int TilePixels)? GetAtlasAlpha(bool itemAtlas);

    /// <summary>Atlas RGBA (bottom row first) plus tile size, for a block's average top colour; null before it loads.</summary>
    (byte[] Rgba, int TilePixels, int AtlasTiles)? GetAtlasRgba(bool itemAtlas);

    /// <summary>Loads an image as RGBA in the same bottom first row order as the atlas; null if it can't be read.</summary>
    (byte[] Rgba, int Width, int Height)? LoadImageRgba(string path);

    void UpdateAtlasRegion(bool itemAtlas, int tileX, int tileY, byte[] rgba);

    void ForgetAtlasCopies();

    void BeginEntity(float hitFlash, float skyLight, float blockLight, float fog = 0f);

    void SetFloat(string name, float value);
    void SetVector3(string name, Vector3 value);
    void SetMatrix4(string name, Matrix4x4 value);

    void DrawModel(IRenderHandle model, Matrix4x4 mvp);

    void DrawModelTranslucent(IRenderHandle model, Matrix4x4 mvp);

    void DrawMesh(IRenderHandle mesh, IRenderHandle? texture, Matrix4x4 mvp, bool doubleSided = false);

    void DrawFireBillboard(Matrix4x4 mvp);

    // Chunk meshes, kept as plain uint names so chunks don't allocate a handle each

    void UploadChunkMesh(ref uint vao, ref uint vbo, ref bool initialized, List<ChunkVertex> vertices);

    void DrawChunkMesh(uint vao, int vertexCount);

    void DeleteChunkMesh(uint vao, uint vbo);

    void DisposeEntityShader();

    IRenderHandle CreateDynamicTexture(int width, int height);

    void UpdateDynamicTexture(IRenderHandle handle, byte[] rgba);

    IRenderHandle CreateRenderTarget(int width, int height);

    void BeginRenderTarget(IRenderHandle target);

    void EndRenderTarget();

    void DrawGlow(float[] vertices, int vertexCount, Matrix4x4 mvp);
}

/// <summary>No op backend, so a headless server and Common run without null checks.</summary>
public sealed class NullRenderBackend : IRenderBackend
{
    public IRenderHandle? LoadModel(string modelPath, string texturePath) => null;
    public IRenderHandle[] LoadModelsWithMtl(string modelPath, string mtlPath) => Array.Empty<IRenderHandle>();
    public IRenderHandle? CreateMesh(float[] vertices, int vertexCount) => null;
    public IRenderHandle? LoadTexture(string path) => null;

    public IRenderHandle? WorldAtlas => null;
    public IRenderHandle? ItemAtlas => null;
    public (byte[,] Alpha, int TilePixels)? GetAtlasAlpha(bool itemAtlas) => null;
    public (byte[] Rgba, int TilePixels, int AtlasTiles)? GetAtlasRgba(bool itemAtlas) => null;
    public (byte[] Rgba, int Width, int Height)? LoadImageRgba(string path) => null;

    public void UpdateAtlasRegion(bool itemAtlas, int tileX, int tileY, byte[] rgba)
    {
    }

    public void ForgetAtlasCopies()
    {
    }

    public void BeginEntity(float hitFlash, float skyLight, float blockLight, float fog = 0f)
    {
    }

    public void SetFloat(string name, float value)
    {
    }

    public void SetVector3(string name, Vector3 value)
    {
    }

    public void SetMatrix4(string name, Matrix4x4 value)
    {
    }

    public void DrawModel(IRenderHandle model, Matrix4x4 mvp)
    {
    }

    public void DrawModelTranslucent(IRenderHandle model, Matrix4x4 mvp)
    {
    }

    public void DrawMesh(IRenderHandle mesh, IRenderHandle? texture, Matrix4x4 mvp, bool doubleSided = false)
    {
    }

    public void DrawFireBillboard(Matrix4x4 mvp)
    {
    }

    public void UploadChunkMesh(ref uint vao, ref uint vbo, ref bool initialized, List<ChunkVertex> vertices)
    {
    }

    public void DrawChunkMesh(uint vao, int vertexCount)
    {
    }

    public void DeleteChunkMesh(uint vao, uint vbo)
    {
    }

    public void DisposeEntityShader()
    {
    }

    private sealed class NullHandle : IRenderHandle
    {
        public void Dispose()
        {
        }
    }

    public IRenderHandle CreateDynamicTexture(int width, int height) => new NullHandle();

    public void UpdateDynamicTexture(IRenderHandle handle, byte[] rgba)
    {
    }

    public IRenderHandle CreateRenderTarget(int width, int height) => new NullHandle();

    public void BeginRenderTarget(IRenderHandle target)
    {
    }

    public void EndRenderTarget()
    {
    }

    public void DrawGlow(float[] vertices, int vertexCount, Matrix4x4 mvp)
    {
    }
}

/// <summary>The currently bound backend. Defaults to <see cref="NullRenderBackend"/>.</summary>
public static class RenderBackend
{
    public static IRenderBackend Current { get; private set; } = new NullRenderBackend();

    public static bool HasGpu { get; private set; }

    public static void Bind(IRenderBackend backend)
    {
        Current = backend;
        HasGpu = backend is not NullRenderBackend;
    }

    public static void Unbind()
    {
        Current = new NullRenderBackend();
        HasGpu = false;
    }
}