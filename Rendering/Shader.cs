using System.Runtime.InteropServices;
using Silk.NET.OpenGL;


namespace DCI.Rendering;

/// <summary>A linked GLSL program; caches uniform locations so the setters skip lookups.</summary>
public class Shader : IDisposable
{
    public uint Handle { get; }

    private readonly Dictionary<string, int> mUniforms = new();

    public Shader(string vertexSrc, string fragmentSrc)
    {
        var gl = GlContext.Gl;

        uint vs = CompileShader(gl, ShaderType.VertexShader, vertexSrc);
        uint fs = CompileShader(gl, ShaderType.FragmentShader, fragmentSrc);

        Handle = gl.CreateProgram();
        gl.AttachShader(Handle, vs);
        gl.AttachShader(Handle, fs);
        gl.LinkProgram(Handle);
        gl.GetProgram(Handle, ProgramPropertyARB.LinkStatus, out int success);

        if (success == 0)
            throw new Exception(gl.GetProgramInfoLog(Handle));

        // Detach and delete the stages now; the linked program keeps its own copy
        gl.DetachShader(Handle, vs);
        gl.DetachShader(Handle, fs);
        gl.DeleteShader(vs);
        gl.DeleteShader(fs);

        gl.GetProgram(Handle, ProgramPropertyARB.ActiveUniforms, out int count);

        for (uint i = 0; i < (uint)count; i++)
        {
            string name = gl.GetActiveUniform(Handle, i, out _, out _);
            mUniforms[name] = gl.GetUniformLocation(Handle, name);
        }
    }

    private static uint CompileShader(GL gl, ShaderType type, string src)
    {
        uint shader = gl.CreateShader(type);
        gl.ShaderSource(shader, src);
        gl.CompileShader(shader);
        gl.GetShader(shader, ShaderParameterName.CompileStatus, out int success);

        if (success == 0)
            throw new Exception(gl.GetShaderInfoLog(shader));

        return shader;
    }

    public void Use() => GlContext.Gl.UseProgram(Handle);

    public bool HasUniform(string name) => mUniforms.ContainsKey(name);

    public void SetInt(string name, int v)
    {
        if (mUniforms.TryGetValue(name, out int loc))
        {
            GlContext.Gl.Uniform1(loc, v);
        }
    }

    public void SetFloat(string name, float v)
    {
        if (mUniforms.TryGetValue(name, out int loc))
        {
            GlContext.Gl.Uniform1(loc, v);
        }
    }

    public void SetVector2(string name, Vector2 v)
    {
        if (mUniforms.TryGetValue(name, out int loc))
        {
            GlContext.Gl.Uniform2(loc, v.X, v.Y);
        }
    }

    public void SetVector3(string name, Vector3 v)
    {
        if (mUniforms.TryGetValue(name, out int loc))
        {
            GlContext.Gl.Uniform3(loc, v.X, v.Y, v.Z);
        }
    }

    /// <summary>Matrix4x4's fields are sequential, so it reads as a float span directly; no transpose, matching the row major GLSL</summary>
    public void SetMatrix4(string name, Matrix4x4 m)
    {
        if (mUniforms.TryGetValue(name, out int loc))
        {
            GlContext.Gl.UniformMatrix4(loc, 1, false,
                MemoryMarshal.Cast<Matrix4x4, float>(MemoryMarshal.CreateSpan(ref m, 1)));
        }
    }

    public void Dispose() => GlContext.Gl.DeleteProgram(Handle);
}
