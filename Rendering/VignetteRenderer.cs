using Silk.NET.OpenGL;

namespace DCI.Rendering;

/// <summary>Edge darkening: multiplies the screen by (1 minus mask * darkness), so dark places get shaded corners.</summary>
public class VignetteRenderer : IDisposable
{
    private const string VERT = "#version 330 core\nlayout(location=0)in vec2 p;layout(location=1)in vec2 t;out vec2 uv;void main(){uv=t;gl_Position=vec4(p,0,1);}";
    private const string FRAG = "#version 330 core\nin vec2 uv;out vec4 c;uniform sampler2D tex;uniform float darkness;void main(){c=vec4(texture(tex,uv).rgb*darkness,1);}";

    private readonly FullscreenQuad mQuad = new();
    private readonly Texture mTexture;
    private readonly uint mProgram;
    private readonly int mDarknessLoc;

    private float mDarkness;

    public VignetteRenderer()
    {
        var gl = GlContext.Gl;
        mTexture = Texture.LoadFromFile("Resources/Misc/vignette.png");
        gl.BindTexture(TextureTarget.Texture2D, mTexture.Handle);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);

        uint vs = gl.CreateShader(ShaderType.VertexShader);
        gl.ShaderSource(vs, VERT);
        gl.CompileShader(vs);
        uint fs = gl.CreateShader(ShaderType.FragmentShader);
        gl.ShaderSource(fs, FRAG);
        gl.CompileShader(fs);
        mProgram = gl.CreateProgram();
        gl.AttachShader(mProgram, vs);
        gl.AttachShader(mProgram, fs);
        gl.LinkProgram(mProgram);
        gl.DeleteShader(vs);
        gl.DeleteShader(fs);
        mDarknessLoc = gl.GetUniformLocation(mProgram, "darkness");
    }

    public void Render(float brightness, float dt)
    {
        float target = Math.Clamp(1f - brightness, 0f, 1f);
        // Eases 1% per frame at 60 fps, expressed per second so it doesn't depend on frame rate
        mDarkness += (target - mDarkness) * (1f - MathF.Pow(0.99f, dt * 60f));
        if (mDarkness < 0.004f) return;

        var gl = GlContext.Gl;
        gl.Disable(EnableCap.DepthTest);
        gl.Enable(EnableCap.Blend);
        gl.BlendFunc(BlendingFactor.Zero, BlendingFactor.OneMinusSrcColor);

        gl.UseProgram(mProgram);
        gl.Uniform1(mDarknessLoc, mDarkness);
        mTexture.Use(TextureUnit.Texture0);
        mQuad.Draw();

        gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        gl.Enable(EnableCap.DepthTest);
    }

    public void Dispose()
    {
        mQuad.Dispose();
        mTexture.Dispose();
        GlContext.Gl.DeleteProgram(mProgram);
    }
}
