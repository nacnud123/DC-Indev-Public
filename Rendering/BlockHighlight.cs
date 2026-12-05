using Silk.NET.OpenGL;


namespace DCI.Rendering;

/// <summary>Draws the black wireframe "selection box" around the block the player is looking at.</summary>
public class BlockHighlight : IDisposable
{
    private readonly uint mVao, mVbo;
    private readonly Shader mShader;

    public BlockHighlight()
    {
        float[] verts = {
            0,0,0, 1,0,0, 1,0,0, 1,0,1, 1,0,1, 0,0,1, 0,0,1, 0,0,0,
            0,1,0, 1,1,0, 1,1,0, 1,1,1, 1,1,1, 0,1,1, 0,1,1, 0,1,0,
            0,0,0, 0,1,0, 1,0,0, 1,1,0, 1,0,1, 1,1,1, 0,0,1, 0,1,1
        };

        var gl = GlContext.Gl;
        mVao = gl.GenVertexArray();
        mVbo = gl.GenBuffer();
        gl.BindVertexArray(mVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVbo);
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, verts, BufferUsageARB.StaticDraw);
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, 0u, (nint)0);
        gl.EnableVertexAttribArray(0);

        mShader = new Shader(File.ReadAllText("Shaders/HighlightVert.glsl"), File.ReadAllText("Shaders/HighlightFrag.glsl"));
    }

    public void Render(Vector3i pos, Matrix4x4 view, Matrix4x4 proj, Vector3 boundsMin, Vector3 boundsMax)
    {
        Vector3 size = (boundsMax - boundsMin) * 1.01f;
        Vector3 offset = boundsMin - (boundsMax - boundsMin) * 0.005f;
        Matrix4x4 model = Matrix4x4.CreateScale(size) * Matrix4x4.CreateTranslation(pos.X + offset.X, pos.Y + offset.Y, pos.Z + offset.Z);
        Matrix4x4 mvp = model * view * proj;

        var gl = GlContext.Gl;
        mShader.Use();
        mShader.SetMatrix4("mvp", mvp);
        gl.LineWidth(2f);
        gl.BindVertexArray(mVao);
        gl.DrawArrays(PrimitiveType.Lines, 0, 24);
        gl.LineWidth(1f);
    }

    public void Dispose()
    {
        var gl = GlContext.Gl;
        gl.DeleteVertexArray(mVao);
        gl.DeleteBuffer(mVbo);
        mShader.Dispose();
    }
}
