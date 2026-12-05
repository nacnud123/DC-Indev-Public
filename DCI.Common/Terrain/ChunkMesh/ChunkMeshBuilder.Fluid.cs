using DCI.Terrain.Blocks;
using DCI.Utils;

namespace DCI.Terrain;

internal static partial class ChunkMeshBuilder
{
    private const float FLUID_UV_INSET = 0.5f / (UvHelper.TILE_COUNT * 16);

    private const float FLOW_WATER = 1f, FLOW_LAVA = 0.5f;
    
    /// <summary>Fluid face whose 4 top corners can sit at different heights, so a stream slopes smoothly</summary>
    internal static void AddFluidFace(List<ChunkVertex> verts, float x, float y, float z, Chunk.Face face,
        BlockType block, FaceLight light, float h00, float h10,
        float h11, float h01, float? flowAngle = null)
    {
        // Sides always run downward; the bottom and still tops don't move
        float flow = block == BlockType.Lava ? FLOW_LAVA : FLOW_WATER;
        float anim = face == Chunk.Face.Bottom ? 0f : flow;

        float faceShade = face switch
        {
            Chunk.Face.Top => 1.0f,
            Chunk.Face.Bottom => 0.5f,
            Chunk.Face.Front or Chunk.Face.Back => 0.8f,
            _ => 0.7f
        };

        var (sky, lr, lg, lb) = light;

        var texCoords = face == Chunk.Face.Top
            ? BlockRegistry.GetTopTexture(block)
            : face == Chunk.Face.Bottom
                ? BlockRegistry.GetBottomTexture(block)
                : BlockRegistry.GetSideTexture(block);

        float u0 = texCoords.TopLeft.X;
        float v0 = texCoords.TopLeft.Y;
        float u1 = texCoords.BottomRight.X;
        float v1 = texCoords.BottomRight.Y;

        // Half a texel inside the tile: on the exact edge, the interpolated UV along a face's border lands in the next tile, so fragment.glsl's floor(uv / TILE) misses the water/lava tint and animation and samples the neighbour (seam lines)
        float insetU = MathF.Sign(u1 - u0) * FLUID_UV_INSET, insetV = MathF.Sign(v1 - v0) * FLUID_UV_INSET;
        u0 += insetU;
        u1 -= insetU;
        v0 += insetV;
        v1 -= insetV;

        float VAt(float h) => v0 + (v1 - v0) * (h - y);

        float u00 = u0, v00 = v0, u10 = u1, v10 = v0, u11 = u1, v11 = v1, u01 = u0, v01 = v1;
        float topAnim = 0f;

        if (face == Chunk.Face.Top && flowAngle.HasValue)
        {
            // One tile turned downstream around the tile corner; the shader wraps it, so nothing is clamped
            float cu = MathF.Max(texCoords.TopLeft.X, texCoords.BottomRight.X);
            float cv = MathF.Max(texCoords.TopLeft.Y, texCoords.BottomRight.Y);
            float half = 0.5f / UvHelper.TILE_COUNT;
            float k = MathF.Cos(flowAngle.Value) * half, s = MathF.Sin(flowAngle.Value) * half;

            (u00, v00) = (cu - k - s, cv - s + k);
            (u10, v10) = (cu + k - s, cv + s + k);
            (u11, v11) = (cu + k + s, cv + s - k);
            (u01, v01) = (cu - k + s, cv - s - k);
            topAnim = flow;
        }

        switch (face)
        {
            case Chunk.Face.Front:
                AddVertexRgb(verts, x, y, z + 1, sky, lr, lg, lb, faceShade, 0, 0, 1, u0, v0, anim);
                AddVertexRgb(verts, x + 1, h11, z + 1, sky, lr, lg, lb, faceShade, 0, 0, 1, u1, VAt(h11), anim);
                AddVertexRgb(verts, x, h01, z + 1, sky, lr, lg, lb, faceShade, 0, 0, 1, u0, VAt(h01), anim);
                AddVertexRgb(verts, x, y, z + 1, sky, lr, lg, lb, faceShade, 0, 0, 1, u0, v0, anim);
                AddVertexRgb(verts, x + 1, y, z + 1, sky, lr, lg, lb, faceShade, 0, 0, 1, u1, v0, anim);
                AddVertexRgb(verts, x + 1, h11, z + 1, sky, lr, lg, lb, faceShade, 0, 0, 1, u1, VAt(h11), anim);
                break;

            case Chunk.Face.Back:
                AddVertexRgb(verts, x, y, z, sky, lr, lg, lb, faceShade, 0, 0, -1, u1, v0, anim);
                AddVertexRgb(verts, x, h00, z, sky, lr, lg, lb, faceShade, 0, 0, -1, u1, VAt(h00), anim);
                AddVertexRgb(verts, x + 1, h10, z, sky, lr, lg, lb, faceShade, 0, 0, -1, u0, VAt(h10), anim);
                AddVertexRgb(verts, x, y, z, sky, lr, lg, lb, faceShade, 0, 0, -1, u1, v0, anim);
                AddVertexRgb(verts, x + 1, h10, z, sky, lr, lg, lb, faceShade, 0, 0, -1, u0, VAt(h10), anim);
                AddVertexRgb(verts, x + 1, y, z, sky, lr, lg, lb, faceShade, 0, 0, -1, u0, v0, anim);
                break;

            case Chunk.Face.Top:
                AddVertexRgb(verts, x, h00, z, sky, lr, lg, lb, faceShade, 0, 1, 0, u00, v00, topAnim);
                AddVertexRgb(verts, x + 1, h11, z + 1, sky, lr, lg, lb, faceShade, 0, 1, 0, u11, v11, topAnim);
                AddVertexRgb(verts, x + 1, h10, z, sky, lr, lg, lb, faceShade, 0, 1, 0, u10, v10, topAnim);
                AddVertexRgb(verts, x, h00, z, sky, lr, lg, lb, faceShade, 0, 1, 0, u00, v00, topAnim);
                AddVertexRgb(verts, x, h01, z + 1, sky, lr, lg, lb, faceShade, 0, 1, 0, u01, v01, topAnim);
                AddVertexRgb(verts, x + 1, h11, z + 1, sky, lr, lg, lb, faceShade, 0, 1, 0, u11, v11, topAnim);
                break;

            case Chunk.Face.Bottom:
                AddVertexRgb(verts, x, y, z, sky, lr, lg, lb, faceShade, 0, -1, 0, u0, v1, anim);
                AddVertexRgb(verts, x + 1, y, z, sky, lr, lg, lb, faceShade, 0, -1, 0, u1, v1, anim);
                AddVertexRgb(verts, x + 1, y, z + 1, sky, lr, lg, lb, faceShade, 0, -1, 0, u1, v0, anim);
                AddVertexRgb(verts, x, y, z, sky, lr, lg, lb, faceShade, 0, -1, 0, u0, v1, anim);
                AddVertexRgb(verts, x + 1, y, z + 1, sky, lr, lg, lb, faceShade, 0, -1, 0, u1, v0, anim);
                AddVertexRgb(verts, x, y, z + 1, sky, lr, lg, lb, faceShade, 0, -1, 0, u0, v0, anim);
                break;

            case Chunk.Face.Right:
                AddVertexRgb(verts, x + 1, y, z, sky, lr, lg, lb, faceShade, 1, 0, 0, u1, v0, anim);
                AddVertexRgb(verts, x + 1, h10, z, sky, lr, lg, lb, faceShade, 1, 0, 0, u1, VAt(h10), anim);
                AddVertexRgb(verts, x + 1, h11, z + 1, sky, lr, lg, lb, faceShade, 1, 0, 0, u0, VAt(h11), anim);
                AddVertexRgb(verts, x + 1, y, z, sky, lr, lg, lb, faceShade, 1, 0, 0, u1, v0, anim);
                AddVertexRgb(verts, x + 1, h11, z + 1, sky, lr, lg, lb, faceShade, 1, 0, 0, u0, VAt(h11), anim);
                AddVertexRgb(verts, x + 1, y, z + 1, sky, lr, lg, lb, faceShade, 1, 0, 0, u0, v0, anim);
                break;

            case Chunk.Face.Left:
                AddVertexRgb(verts, x, y, z + 1, sky, lr, lg, lb, faceShade, -1, 0, 0, u1, v0, anim);
                AddVertexRgb(verts, x, h01, z + 1, sky, lr, lg, lb, faceShade, -1, 0, 0, u1, VAt(h01), anim);
                AddVertexRgb(verts, x, h00, z, sky, lr, lg, lb, faceShade, -1, 0, 0, u0, VAt(h00), anim);
                AddVertexRgb(verts, x, y, z + 1, sky, lr, lg, lb, faceShade, -1, 0, 0, u1, v0, anim);
                AddVertexRgb(verts, x, h00, z, sky, lr, lg, lb, faceShade, -1, 0, 0, u0, VAt(h00), anim);
                AddVertexRgb(verts, x, y, z, sky, lr, lg, lb, faceShade, -1, 0, 0, u0, v0, anim);
                break;
        }
    }
}