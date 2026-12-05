using Silk.NET.OpenGL;

namespace DCI.Rendering;

/// <summary>Draws the crosshair at the centre of the screen with a tiny inline shader.</summary>
public class Crosshair : IDisposable
{
    private readonly uint mVao, mVbo, mShader;

    public Crosshair()
    {
        float s = 0.02f;
        float[] verts = { -s, 0, s, 0, 0, -s * 1.5f, 0, s * 1.5f };

        var gl = GlContext.Gl;
        mVao = gl.GenVertexArray();
        mVbo = gl.GenBuffer();
        gl.BindVertexArray(mVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVbo);
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, verts, BufferUsageARB.StaticDraw);
        gl.VertexAttribPointer(0, 2, GLEnum.Float, false, 0, 0);
        gl.EnableVertexAttribArray(0);

        uint vs = gl.CreateShader(ShaderType.VertexShader);
        gl.ShaderSource(vs, "#version 330 core\nlayout(location=0)in vec2 p;void main(){gl_Position=vec4(p,0,1);}");
        gl.CompileShader(vs);

        uint fs = gl.CreateShader(ShaderType.FragmentShader);
        gl.ShaderSource(fs, "#version 330 core\nout vec4 c;void main(){c=vec4(1);}");
        gl.CompileShader(fs);

        mShader = gl.CreateProgram();
        gl.AttachShader(mShader, vs);
        gl.AttachShader(mShader, fs);
        gl.LinkProgram(mShader);
        gl.DeleteShader(vs);
        gl.DeleteShader(fs);
    }

    /// <summary>Draws the crosshair; caller is expected to disable depth testing beforehand.</summary>
    public void Render()
    {
        var gl = GlContext.Gl;
        gl.UseProgram(mShader);
        gl.BindVertexArray(mVao);
        gl.DrawArrays(PrimitiveType.Lines, 0, 4);
    }

    public void Dispose()
    {
        var gl = GlContext.Gl;
        gl.DeleteVertexArray(mVao);
        gl.DeleteBuffer(mVbo);
        gl.DeleteProgram(mShader);
    }
}
