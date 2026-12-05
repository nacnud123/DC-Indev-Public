using System.Runtime.InteropServices;
using Silk.NET.OpenGL;


namespace DCI.Rendering;

/// <summary>Draws the "crack" overlay cube shown over a block while the player is breaking it.</summary>
public class BlockBreakOverlay : IDisposable
{
    private readonly uint mVao, mVbo, mShader;

    private const string VERTEX_SHADER_SOURCE = @"#version 330 core
layout(location=0) in vec3 aPos;
layout(location=1) in vec2 aUv;
uniform mat4 mvp;
out vec2 vUv;
void main() {
    gl_Position = mvp * vec4(aPos, 1.0);
    vUv = aUv;
}";

    private const string FRAGMENT_SHADER_SOURCE = @"#version 330 core
in vec2 vUv;
out vec4 fragColor;
uniform sampler2D breakTexture;
void main() {
    float a = texture(breakTexture, vUv).a;
    fragColor = vec4(0.0, 0.0, 0.0, a * 0.6);
}";

    public BlockBreakOverlay()
    {
        var gl = GlContext.Gl;

        mVao = gl.GenVertexArray();
        mVbo = gl.GenBuffer();
        gl.BindVertexArray(mVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVbo);
        unsafe
        {
            // Reserve storage only; vertex data is rewritten every Render() via BufferSubData since it depends on the targeted block
            gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(36 * 5 * sizeof(float)), null, BufferUsageARB.DynamicDraw);
        }
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, (uint)(5 * sizeof(float)), (nint)0);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(1, 2, GLEnum.Float, false, (uint)(5 * sizeof(float)), (nint)(3 * sizeof(float)));
        gl.EnableVertexAttribArray(1);

        uint vs = gl.CreateShader(ShaderType.VertexShader);
        gl.ShaderSource(vs, VERTEX_SHADER_SOURCE);
        gl.CompileShader(vs);

        uint fs = gl.CreateShader(ShaderType.FragmentShader);
        gl.ShaderSource(fs, FRAGMENT_SHADER_SOURCE);
        gl.CompileShader(fs);

        mShader = gl.CreateProgram();
        gl.AttachShader(mShader, vs);
        gl.AttachShader(mShader, fs);
        gl.LinkProgram(mShader);
        gl.DeleteShader(vs);
        gl.DeleteShader(fs);
    }

    public void Render(Vector3i pos, int stage, Matrix4x4 view, Matrix4x4 proj, Texture breakTexture)
    {
        if (stage < 0 || stage > 6)
            return;

        float u0 = stage / 7f;
        float u1 = (stage + 1) / 7f;

        // Slightly larger than the block so the overlay doesn't z fight its faces
        const float e = 0.001f;
        float x0 = pos.X - e, y0 = pos.Y - e, z0 = pos.Z - e;
        float x1 = pos.X + 1 + e, y1 = pos.Y + 1 + e, z1 = pos.Z + 1 + e;

        float[] verts = {
            x0,y0,z1, u0,1, x1,y0,z1, u1,1, x1,y1,z1, u1,0,
            x0,y0,z1, u0,1, x1,y1,z1, u1,0, x0,y1,z1, u0,0,
            x1,y0,z0, u0,1, x0,y0,z0, u1,1, x0,y1,z0, u1,0,
            x1,y0,z0, u0,1, x0,y1,z0, u1,0, x1,y1,z0, u0,0,
            x1,y0,z1, u0,1, x1,y0,z0, u1,1, x1,y1,z0, u1,0,
            x1,y0,z1, u0,1, x1,y1,z0, u1,0, x1,y1,z1, u0,0,
            x0,y0,z0, u0,1, x0,y0,z1, u1,1, x0,y1,z1, u1,0,
            x0,y0,z0, u0,1, x0,y1,z1, u1,0, x0,y1,z0, u0,0,
            x0,y1,z1, u0,1, x1,y1,z1, u1,1, x1,y1,z0, u1,0,
            x0,y1,z1, u0,1, x1,y1,z0, u1,0, x0,y1,z0, u0,0,
            x0,y0,z0, u0,1, x1,y0,z0, u1,1, x1,y0,z1, u1,0,
            x0,y0,z0, u0,1, x1,y0,z1, u1,0, x0,y0,z1, u0,0,
        };

        var gl = GlContext.Gl;
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVbo);
        gl.BufferSubData<float>(BufferTargetARB.ArrayBuffer, 0, verts);

        Matrix4x4 mvp = Matrix4x4.Identity * view * proj;
        gl.UseProgram(mShader);
        int mvpLoc = gl.GetUniformLocation(mShader, "mvp");
        gl.UniformMatrix4(mvpLoc, 1, false,
            MemoryMarshal.Cast<Matrix4x4, float>(MemoryMarshal.CreateSpan(ref mvp, 1)));

        breakTexture.Use(TextureUnit.Texture0);
        gl.Uniform1(gl.GetUniformLocation(mShader, "breakTexture"), 0);

        gl.Enable(EnableCap.Blend);
        gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        gl.Disable(EnableCap.CullFace);
        gl.Enable(EnableCap.PolygonOffsetFill);
        gl.PolygonOffset(-1f, -1f);

        gl.BindVertexArray(mVao);
        gl.DrawArrays(PrimitiveType.Triangles, 0, 36);

        gl.Disable(EnableCap.PolygonOffsetFill);
        gl.Enable(EnableCap.CullFace);
        gl.Disable(EnableCap.Blend);
    }

    public void Dispose()
    {
        var gl = GlContext.Gl;
        gl.DeleteVertexArray(mVao);
        gl.DeleteBuffer(mVbo);
        gl.DeleteProgram(mShader);
    }
}
