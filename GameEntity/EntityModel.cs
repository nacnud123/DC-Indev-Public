using Silk.NET.OpenGL;
using DCI.Rendering;
using DCI.Utils;
using Shader = DCI.Rendering.Shader;

namespace DCI.GameEntity;

/// <summary>A mesh and texture for an entity (or one material group of a model), loaded from .obj and cached by path.</summary>
public class EntityModel : IDisposable
{
    private static readonly Dictionary<string, EntityModel> Cache = new();
    private static readonly Dictionary<string, EntityModel[]> MtlCache = new();

    public uint Vao { get; }
    public uint Vbo { get; }
    public int VertexCount { get; }
    public Texture Texture { get; }

    /// <summary>False for geometry only models, which share one placeholder texture that mustn't be deleted</summary>
    private readonly bool mOwnsTexture;

    private EntityModel(uint vao, uint vbo, int vertexCount, Texture texture, bool ownsTexture)
    {
        Vao = vao;
        Vbo = vbo;
        VertexCount = vertexCount;
        Texture = texture;
        mOwnsTexture = ownsTexture;
    }

    public static EntityModel Load(string modelPath, string texturePath)
    {
        string key = $"{modelPath}|{texturePath}";

        if (Cache.TryGetValue(key, out var cached))
            return cached;

        var loader = new ObjLoader();
        loader.Load(modelPath);

        var model = Upload(loader.Vertices, loader.VertexCount, Texture.LoadFromFile(texturePath));
        Cache[key] = model;
        return model;
    }

    public static EntityModel[] LoadWithMtl(string modelPath, string mtlPath)
    {
        string key = $"{modelPath}|{mtlPath}";

        if (MtlCache.TryGetValue(key, out var cached))
            return cached;

        var loader = new ObjLoader();
        loader.Load(modelPath);

        var matTextures = MtlLoader.Load(mtlPath);
        var results = new List<EntityModel>();

        foreach (var (mat, verts) in loader.MaterialGroups)
        {
            if (verts.Length == 0)
                continue;

            if (!matTextures.TryGetValue(mat, out var texPath))
                continue;

            results.Add(Upload(verts, verts.Length / ObjLoader.FLOATS_PER_VERTEX, Texture.LoadFromFile(texPath)));
        }

        var parts = results.ToArray();
        MtlCache[key] = parts;
        return parts;
    }

    private static EntityModel Upload(float[] vertices, int vertexCount, Texture texture, bool ownsTexture = true)
    {
        var gl = GlContext.Gl;
        uint vao = gl.GenVertexArray();
        uint vbo = gl.GenBuffer();
        gl.BindVertexArray(vao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, vbo);
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, vertices, BufferUsageARB.StaticDraw);

        uint stride = (uint)(ObjLoader.FLOATS_PER_VERTEX * sizeof(float));
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, stride, 0);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(1, 2, GLEnum.Float, false, stride, (nint)(3 * sizeof(float)));
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(2, 3, GLEnum.Float, false, stride, (nint)(5 * sizeof(float)));
        gl.EnableVertexAttribArray(2);

        gl.BindVertexArray(0);
        return new EntityModel(vao, vbo, vertexCount, texture, ownsTexture);
    }

    public void DrawWith(Texture texture, Shader shader, Matrix4x4 mvp)
    {
        shader.SetMatrix4("mvp", mvp);
        texture.Use(TextureUnit.Texture0);
        var gl = GlContext.Gl;
        gl.BindVertexArray(Vao);
        gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)VertexCount);
    }

    public static EntityModel LoadGeometry(string modelPath)
    {
        // Distinct suffix so this never collides with a Load() of the same model that does carry a texture
        string key = $"{modelPath}|<geometry>";

        if (Cache.TryGetValue(key, out var cached))
            return cached;

        var loader = new ObjLoader();
        loader.Load(modelPath);

        var model = Upload(loader.Vertices, loader.VertexCount, PlaceholderTexture(), ownsTexture: false);
        Cache[key] = model;
        return model;
    }

    private static Texture? sPlaceholder;

    private static Texture PlaceholderTexture()
    {
        if (sPlaceholder != null)
            return sPlaceholder;

        var gl = GlContext.Gl;
        uint handle = gl.GenTexture();

        gl.ActiveTexture(TextureUnit.Texture0);
        gl.BindTexture(TextureTarget.Texture2D, handle);
        gl.TexImage2D<byte>(TextureTarget.Texture2D, 0, InternalFormat.Rgba, 1, 1, 0,
                            PixelFormat.Rgba, PixelType.UnsignedByte, new byte[] { 255, 255, 255, 255 });
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        gl.BindTexture(TextureTarget.Texture2D, 0);

        return sPlaceholder = new Texture(handle, 1, 1);
    }

    public static void DisposeAll()
    {
        foreach (var model in Cache.Values)
        {
            model.Dispose();
        }
        Cache.Clear();

        foreach (var parts in MtlCache.Values)
        {
            foreach (var model in parts)
            {
                model.Dispose();
            }
        }
        MtlCache.Clear();

        // Owned by no model, so nothing else would ever free it
        sPlaceholder?.Dispose();
        sPlaceholder = null;
    }

    public void Dispose()
    {
        var gl = GlContext.Gl;
        gl.DeleteVertexArray(Vao);
        gl.DeleteBuffer(Vbo);

        if (mOwnsTexture)
        {
            Texture.Dispose();
        }
    }
}
