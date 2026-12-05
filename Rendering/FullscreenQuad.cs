using Silk.NET.OpenGL;

namespace DCI.Rendering;

/// <summary>A quad covering the whole viewport, for full screen passes.</summary>
public class FullscreenQuad : IDisposable
{
    private uint mVao, mVbo;

    public FullscreenQuad()
    {
        float[] verts =
        {
            -1f, -1f, 0f, 0f,
            1f, -1f, 1f, 0f,
            1f, 1f, 1f, 1f,
            -1f, -1f, 0f, 0f,
            1f, 1f, 1f, 1f,
            -1f, 1f, 0f, 1f,
        };

        var gl = GlContext.Gl;
        mVao = gl.GenVertexArray();
        mVbo = gl.GenBuffer();

        gl.BindVertexArray(mVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVbo);
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, verts, BufferUsageARB.StaticDraw);
        // Interleaved: stride 16 bytes = 2 pos floats + 2 uv floats per vertex
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(0, 2, GLEnum.Float, false, 16, 0);
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(1, 2, GLEnum.Float, false, 16, 8);
        gl.BindVertexArray(0);
    }

    /// <summary>Draws the quad; bind the shader and texture first.</summary>
    public void Draw()
    {
        var gl = GlContext.Gl;
        gl.BindVertexArray(mVao);
        gl.DrawArrays(PrimitiveType.Triangles, 0, 6);
        gl.BindVertexArray(0);
    }

    public void Dispose()
    {
        var gl = GlContext.Gl;
        gl.DeleteVertexArray(mVao);
        gl.DeleteBuffer(mVbo);
    }
}
