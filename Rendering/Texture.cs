using System.Numerics;
using Silk.NET.OpenGL;
using StbImageSharp;
using DCI.Core;
using DCI.Rendering;
using DCI.Utils;

/// <summary>A GL 2D texture: loads from disk with pixel art filtering and frees itself on dispose.</summary>
public class Texture : IDisposable
{
    public readonly uint Handle;
    public int Width { get; private set; }
    public int Height { get; private set; }

    private bool mIsDisposed = false;

    private static readonly List<(Texture Texture, string Path, bool Mipmaps, bool IsAtlas)> sLoaded = new();

    public Texture(uint glHandle, int width = 0, int height = 0)
    {
        Handle = glHandle;
        Width = width;
        Height = height;
    }

    public static Texture LoadFromFile(string path, bool repeat = false, bool mipmaps = false, bool isAtlas = false)
    {
        var gl = DCI.Rendering.GlContext.Gl;
        uint handle = gl.GenTexture();

        gl.ActiveTexture(TextureUnit.Texture0);
        gl.BindTexture(TextureTarget.Texture2D, handle);

        var image = Decode(path, isAtlas);

        int width = image.Width, height = image.Height;
        gl.TexImage2D<byte>(TextureTarget.Texture2D, 0, InternalFormat.Rgba,
            (uint)width, (uint)height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, image.Data);

        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);

        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS,
            repeat ? (int)TextureWrapMode.Repeat : (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT,
            repeat ? (int)TextureWrapMode.Repeat : (int)TextureWrapMode.ClampToEdge);

        float[] borderColor = [0f, 0f, 0f, 0f];
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureBorderColor, borderColor);

        if (mipmaps)
        {
            gl.GenerateMipmap(TextureTarget.Texture2D);
        }
        else
        {
            // Explicitly clamp to mip level 0 so the driver doesn't treat the texture as incomplete (sampling black)
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMaxLevel, 0);
        }

        var texture = new Texture(handle, width, height);
        sLoaded.Add((texture, path, mipmaps, isAtlas));
        return texture;
    }

    internal static ImageResult Decode(string path, bool isAtlas = false)
    {
        StbImage.stbi_set_flip_vertically_on_load(1);

        ImageResult image;
        using (Stream stream = Assets.Open(path))
        {
            image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        }

        // A pack's atlas with the wrong shape would put tiles in the wrong place
        if (isAtlas && !IsValidAtlas(image.Width, image.Height))
        {
            Console.WriteLine(
                $"{path} from {Assets.ActiveName} is {image.Width}x{image.Height}; atlases must be square, " +
                $"{UvHelper.TILE_COUNT} tiles across, with a power-of-two tile size. Using the game's own.");
            using var own = File.OpenRead(path);
            image = ImageResult.FromStream(own, ColorComponents.RedGreenBlueAlpha);
        }

        return image;
    }

    /// <summary>Square, TILE_COUNT tiles across, with a power-of-two tile size so tile edges land on texel edges</summary>
    public static bool IsValidAtlas(int width, int height) =>
        width == height && width % UvHelper.TILE_COUNT == 0 && BitOperations.IsPow2(width / UvHelper.TILE_COUNT);

    public static Texture LoadFromMemory(byte[] pngBytes, bool repeat = false, bool mipmaps = false)
    {
        StbImage.stbi_set_flip_vertically_on_load(1);
        var image = ImageResult.FromMemory(pngBytes, ColorComponents.RedGreenBlueAlpha);

        var gl = GlContext.Gl;
        uint handle = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, handle);

        gl.TexImage2D<byte>(TextureTarget.Texture2D, 0, InternalFormat.Rgba,
            (uint)image.Width, (uint)image.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, image.Data);

        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);

        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS,
            repeat ? (int)TextureWrapMode.Repeat : (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT,
            repeat ? (int)TextureWrapMode.Repeat : (int)TextureWrapMode.ClampToEdge);

        float[] borderColor = [0f, 0f, 0f, 0f];
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureBorderColor, borderColor);

        if (mipmaps)
        {
            gl.GenerateMipmap(TextureTarget.Texture2D);
        }
        else
        {
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMaxLevel, 0);
        }

        return new Texture(handle, image.Width, image.Height);
    }

    public void Use(TextureUnit unit)
    {
        var gl = DCI.Rendering.GlContext.Gl;
        gl.ActiveTexture(unit);
        gl.BindTexture(TextureTarget.Texture2D, Handle);
    }

    public static void ReloadAll()
    {
        var gl = GlContext.Gl;
        foreach (var (texture, path, mipmaps, isAtlas) in sLoaded)
        {
            var image = Decode(path, isAtlas);
            gl.BindTexture(TextureTarget.Texture2D, texture.Handle);
            gl.TexImage2D<byte>(TextureTarget.Texture2D, 0, InternalFormat.Rgba, (uint)image.Width, (uint)image.Height,
                0,
                PixelFormat.Rgba, PixelType.UnsignedByte, image.Data);
            if (mipmaps)
            {
                gl.GenerateMipmap(TextureTarget.Texture2D);
            }
            texture.Width = image.Width;
            texture.Height = image.Height;
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    public static Texture FromRgba(byte[] rgba, int width, int height, bool repeat)
    {
        var gl = GlContext.Gl;
        uint handle = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, handle);
        gl.TexImage2D<byte>(TextureTarget.Texture2D, 0, InternalFormat.Rgba, (uint)width, (uint)height, 0,
            PixelFormat.Rgba, PixelType.UnsignedByte, rgba);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        var wrap = repeat ? (int)TextureWrapMode.Repeat : (int)TextureWrapMode.ClampToEdge;
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, wrap);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, wrap);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMaxLevel, 0);
        return new Texture(handle, width, height);
    }

    /// <summary>Try/catch swallows errors deleting a texture whose GL context may already be gone (e.g. shutdown).</summary>
    protected virtual void Dispose(bool disposing)
    {
        if (!mIsDisposed)
        {
            if (disposing)
            {
                sLoaded.RemoveAll(e => ReferenceEquals(e.Texture, this));
                try
                {
                    DCI.Rendering.GlContext.Gl.DeleteTexture(Handle);
                }
                catch
                {
                }
            }

            mIsDisposed = true;
        }
    }
}