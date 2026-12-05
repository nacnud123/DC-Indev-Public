using Silk.NET.OpenGL;

using DCI.GameEntity;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.Rendering;

/// <summary>A soft blended disc on the ground under each living entity, instead of real shadows.</summary>
public class BlobShadowRenderer : IDisposable
{
    private const int   DISC_SEGMENTS = 16;
    private const float FADE_DISTANCE = 64f;
    private const float MAX_DROP = 6f;
    private const float Y_BIAS = 0.004f;

    private readonly Shader mShader;
    private readonly uint mVao;
    private readonly uint mVbo;
    private readonly int mVertexCount;
    
    private const float SHADOW_RANGE_SQ = 16f * 16f;

    public BlobShadowRenderer()
    {
        mShader = new Shader(File.ReadAllText("Shaders/ShadowDiscVert.glsl"), File.ReadAllText("Shaders/ShadowDiscFrag.glsl"));
        (mVao, mVbo, mVertexCount) = BuildDisc();
    }

    public void Render(IEnumerable<Entity> entities, World world, Matrix4x4 view, Matrix4x4 proj, Vector3 cameraPos)
    {
        var gl = GlContext.Gl;
        // Depth tested without depth writes, and no culling since the disc is one sided
        gl.Enable(EnableCap.Blend);
        gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        gl.DepthMask(false);
        gl.Disable(EnableCap.CullFace);

        mShader.Use();
        gl.BindVertexArray(mVao);

        mShader.SetVector3("uFogColor", Entity.FogColor);
        
        foreach (var entity in entities)
        {
            if (!entity.IsAlive)
                continue;

            var pos = entity.RenderPosition;
            float shadowSize = entity.ShadowSize;
            if (shadowSize <= 0f)
                continue;

            float dx = pos.X - cameraPos.X;
            float dz = pos.Z - cameraPos.Z;
            if (dx * dx + dz * dz > FADE_DISTANCE * FADE_DISTANCE)
                continue;

            float distSq = Vector3.DistanceSquared(pos, cameraPos);
            if (distSq >= SHADOW_RANGE_SQ)
                continue;
            float alpha = 1f - distSq / SHADOW_RANGE_SQ;

            // Before the ground search, which is the costly part
            if (Entity.IsLostInFog(pos, shadowSize))
                continue;

            if (!TryFindGroundY(pos, world, out float groundY))
                continue;

            float heightAbove = pos.Y - groundY;
            alpha *= (1f - Math.Clamp(heightAbove / MAX_DROP, 0f, 1f)) * 0.6f;

            if (alpha <= 0f)
                continue;

            Matrix4x4 mvp = Matrix4x4.CreateScale(shadowSize) * Matrix4x4.CreateTranslation(pos.X, groundY + Y_BIAS, pos.Z) * view * proj;

            mShader.SetMatrix4("mvp", mvp);
            mShader.SetFloat("uAlpha", alpha);
            var shadowPos = new Vector3(pos.X, groundY, pos.Z);
            mShader.SetFloat("uFog", Entity.FogAmount(shadowPos));
            gl.DrawArrays(PrimitiveType.TriangleFan, 0, (uint)mVertexCount);
        }

        gl.BindVertexArray(0);
        gl.Enable(EnableCap.CullFace);
        gl.DepthMask(true);
        gl.Disable(EnableCap.Blend);
    }

    private bool TryFindGroundY(Vector3 pos, World world, out float groundY)
    {
        int ex = (int)MathF.Floor(pos.X);
        int ez = (int)MathF.Floor(pos.Z);
        int startY = (int)MathF.Floor(pos.Y);

        for (int by = startY; by >= startY - (int)MAX_DROP; by--)
        {
            var block = world.GetBlock(ex, by, ez);
            if (block != BlockType.Air && BlockRegistry.IsSolid(block))
            {
                groundY = by + 1;
                return true;
            }
        }

        groundY = 0f;
        return false;
    }

    private static (uint vao, uint vbo, int count) BuildDisc()
    {
        int count  = 2 + DISC_SEGMENTS;
        var verts  = new float[count * 2];

        verts[0] = 0f;
        verts[1] = 0f;

        for (int i = 0; i <= DISC_SEGMENTS; i++)
        {
            float angle  = i * MathF.PI * 2f / DISC_SEGMENTS;
            verts[(i + 1) * 2]     = MathF.Cos(angle);
            verts[(i + 1) * 2 + 1] = MathF.Sin(angle);
        }

        var gl = GlContext.Gl;
        uint vao = gl.GenVertexArray();
        uint vbo = gl.GenBuffer();
        gl.BindVertexArray(vao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, vbo);
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, verts, BufferUsageARB.StaticDraw);
        gl.VertexAttribPointer(0, 2, GLEnum.Float, false, (uint)(2 * sizeof(float)), 0);
        gl.EnableVertexAttribArray(0);
        gl.BindVertexArray(0);

        return (vao, vbo, count);
    }

    public void Dispose()
    {
        var gl = GlContext.Gl;
        gl.DeleteVertexArray(mVao);
        gl.DeleteBuffer(mVbo);
        mShader.Dispose();
    }
}
