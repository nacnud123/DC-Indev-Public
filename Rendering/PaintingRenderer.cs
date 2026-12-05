using Silk.NET.OpenGL;

using System.Linq;
using DCI.GameEntity;
using DCI.Terrain;

namespace DCI.Rendering;

/// <summary>Draws every painting, rebuilding all their geometry into one dynamic buffer each frame.</summary>
public class PaintingRenderer : IDisposable
{
    private uint mVao;
    private uint mVbo;

    private const int STRIDE = 8;

    public void Init()
    {
        var gl = GlContext.Gl;
        mVao = gl.GenVertexArray();
        mVbo = gl.GenBuffer();

        gl.BindVertexArray(mVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVbo);
        unsafe
        {
            gl.BufferData(BufferTargetARB.ArrayBuffer, 0, (void*)null, BufferUsageARB.DynamicDraw);
        }

        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, (uint)(STRIDE * sizeof(float)), 0);

        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(1, 2, GLEnum.Float, false, (uint)(STRIDE * sizeof(float)), (nint)(3 * sizeof(float)));

        gl.EnableVertexAttribArray(2);
        gl.VertexAttribPointer(2, 3, GLEnum.Float, false, (uint)(STRIDE * sizeof(float)), (nint)(5 * sizeof(float)));

        gl.BindVertexArray(0);
    }

    /// <summary>Rebuilds the painting quad geometry from scratch and draws every painting in one pass.</summary>
    public void Render(World world, IEnumerable<PaintingEntity> paintings, Texture paintingsTexture, Matrix4x4 view, Matrix4x4 proj)
    {
        var paintingList = paintings.ToList();
        if (paintingList.Count == 0)
            return;

        var verts = new List<float>();
        foreach (var p in paintingList)
        {
            BuildFaces(verts, p);
        }

        var shader = GlRenderBackend.Active.EntityShader;

        var gl = GlContext.Gl;
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVbo);
        var data = verts.ToArray();
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, data, BufferUsageARB.DynamicDraw);

        gl.Disable(EnableCap.CullFace);
        shader.Use();
        shader.SetFloat("uHitFlash", 0f);
        shader.SetFloat("uHurt", 0f);
        shader.SetVector3("uFogColor", Entity.FogColor);
        shader.SetMatrix4("mvp", view * proj);
        paintingsTexture.Use(TextureUnit.Texture0);
        shader.SetInt("tex", 0);
        gl.BindVertexArray(mVao);

        // One draw call per painting because each has its own sky/block light uniforms
        int vertOffset = 0;
        foreach (var p in paintingList)
        {
            int vertCount = p.Art.WidthBlocks * p.Art.HeightBlocks * 6;
            int first = vertOffset;
            vertOffset += vertCount;

            // Hidden in the fog: skipped, but its vertices are still in the buffer, so the offset has already moved on
            if (Entity.IsLostInFog(p.Position, MathF.Max(p.Art.WidthBlocks, p.Art.HeightBlocks)))
                continue;

            int bx = (int)MathF.Floor(p.Position.X);
            int by = (int)MathF.Floor(p.Position.Y);
            int bz = (int)MathF.Floor(p.Position.Z);
            shader.SetFloat("skyLight", world.GetSkyLight(bx, by, bz) / (float)Terrain.Chunk.MAX_LIGHT);
            shader.SetFloat("blockLight", world.GetBlockLight(bx, by, bz) / (float)Terrain.Chunk.MAX_LIGHT);
            shader.SetFloat("uFog", Entity.FogAmount(p.Position));
            gl.DrawArrays(PrimitiveType.Triangles, first, (uint)vertCount);
        }

        gl.BindVertexArray(0);
        gl.Enable(EnableCap.CullFace);
    }

    /// <summary>Covers a painting with one quad per block, each with its own UV tile</summary>
    private static void BuildFaces(List<float> verts, PaintingEntity p)
    {
        var right = PaintingEntity.WallRightVectors[p.Facing];
        var up = Vector3.UnitY;
        var forward = PaintingEntity.FacingVectors[p.Facing];

        float totalW = p.Art.WidthBlocks;
        float totalH = p.Art.HeightBlocks;
        float atlasSize = 256f;

        for (int tx = 0; tx < p.Art.WidthBlocks; tx++)
        {
            for (int ty = 0; ty < p.Art.HeightBlocks; ty++)
            {
                float offsetRight = tx - totalW / 2f + 0.5f;
                float offsetUp = ty - totalH / 2f + 0.5f;
                var tileCenter = p.Position + right * offsetRight + up * offsetUp;

                var tl = tileCenter - right * 0.5f + up * 0.5f;
                var tr = tileCenter + right * 0.5f + up * 0.5f;
                var bl = tileCenter - right * 0.5f - up * 0.5f;
                var br = tileCenter + right * 0.5f - up * 0.5f;

                // U runs right to left, since the wall's right and the atlas columns are mirrored
                float u1 = (p.Art.OffsetX + p.Art.SizeX - tx * 16) / atlasSize;
                float u2 = (p.Art.OffsetX + p.Art.SizeX - (tx + 1) * 16) / atlasSize;

                float vBotEdge = 1f - (p.Art.OffsetY + p.Art.SizeY - ty * 16) / atlasSize;
                float vTopEdge = 1f - (p.Art.OffsetY + p.Art.SizeY - (ty + 1) * 16) / atlasSize;

                EmitVertex(verts, tl, u1, vTopEdge, forward);
                EmitVertex(verts, bl, u1, vBotEdge, forward);
                EmitVertex(verts, br, u2, vBotEdge, forward);

                EmitVertex(verts, br, u2, vBotEdge, forward);
                EmitVertex(verts, tr, u2, vTopEdge, forward);
                EmitVertex(verts, tl, u1, vTopEdge, forward);
            }
        }
    }

    private static void EmitVertex(List<float> verts, Vector3 pos, float u, float v, Vector3 norm)
    {
        verts.Add(pos.X);
        verts.Add(pos.Y);
        verts.Add(pos.Z);
        verts.Add(u);
        verts.Add(v);
        verts.Add(norm.X);
        verts.Add(norm.Y);
        verts.Add(norm.Z);
    }

    public void Dispose()
    {
        var gl = GlContext.Gl;
        gl.DeleteVertexArray(mVao);
        gl.DeleteBuffer(mVbo);
    }
}
