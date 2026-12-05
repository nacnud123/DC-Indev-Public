using Silk.NET.OpenGL;

namespace DCI.Rendering;

/// <summary>Offscreen colour and depth target, used by the post effects and the F7 map tiles.</summary>
public class AsciiFramebuffer : IDisposable
{
    public uint Fbo { get; private set; }
    public uint ColorTexture { get; private set; }
    public uint DepthTexture { get; private set; }
    private int mWidth, mHeight;

    public int Width => mWidth;
    public int Height => mHeight;
    
    /// <summary>Must be recreated (not resized) if the render resolution changes</summary>
    public AsciiFramebuffer(int width, int height)
    {
        mWidth = width;
        mHeight = height;

        var gl = GlContext.Gl;

        Fbo = gl.GenFramebuffer();
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, Fbo);

        ColorTexture = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, ColorTexture);
        unsafe
        {
            gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgb,
                (uint)width, (uint)height, 0, PixelFormat.Rgb, PixelType.UnsignedByte, (void*)null);
        }
        // Nearest filtering keeps the pixel blocks the ASCII pass reads crisp
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
            TextureTarget.Texture2D, ColorTexture, 0);

        DepthTexture = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, DepthTexture);
        unsafe
        {
            gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Depth24Stencil8,
                (uint)width, (uint)height, 0, PixelFormat.DepthStencil, PixelType.UnsignedInt248, (void*)null);
        }
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthStencilAttachment,
            TextureTarget.Texture2D, DepthTexture, 0);

        gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    public void Dispose()
    {
        var gl = GlContext.Gl;
        gl.DeleteFramebuffer(Fbo);
        gl.DeleteTexture(ColorTexture);
        gl.DeleteTexture(DepthTexture);
    }
}
