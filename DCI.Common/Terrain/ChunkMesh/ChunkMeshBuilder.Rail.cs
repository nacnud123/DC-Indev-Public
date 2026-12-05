using DCI.Terrain.Blocks.Interaction;
using DCI.Utils;

namespace DCI.Terrain;

internal static partial class ChunkMeshBuilder
{
    internal static void AddRail(List<ChunkVertex> verts, float x, float y, float z, int shape, bool isPoweredRail,
        bool powered, FaceLight light, bool detector = false)
    {
        var (sl, blR, blG, blB) = light;
        const float THICKNESS = 1f / 64f;

        float yN = y + (shape == BlockRail.ASCEND_N ? 1f : 0f) + THICKNESS;
        float yS = y + (shape == BlockRail.ASCEND_S ? 1f : 0f) + THICKNESS;
        float yE = y + (shape == BlockRail.ASCEND_E ? 1f : 0f) + THICKNESS;
        float yW = y + (shape == BlockRail.ASCEND_W ? 1f : 0f) + THICKNESS;

        // Curves and straights share one quad shape; only the texture tile differs
        var tex = BlockRail.IsCurve(shape) ? UvHelper.FromTileCoords(5, 7)
            : !isPoweredRail ? UvHelper.FromTileCoords(4, 7)
            : powered ? UvHelper.FromTileCoords(6, 7)
            : detector ? UvHelper.FromTileCoords(8, 7)
            : UvHelper.FromTileCoords(7, 7);

        float rot = shape switch
        {
            BlockRail.FLAT_EW or BlockRail.ASCEND_E or BlockRail.ASCEND_W => MathF.PI / 2f,
            BlockRail.CURVE_SE => MathF.PI / 2f, BlockRail.CURVE_SW => MathF.PI, BlockRail.CURVE_NW => -MathF.PI / 2f,
            _ => 0f,
        };

        // Rotates corners around the cell centre, so one texture covers every straight and curve
        Vector2 R(float lx, float lz) => new(
            x + .5f + (lx - .5f) * MathF.Cos(rot) - (lz - .5f) * MathF.Sin(rot),
            z + .5f + (lx - .5f) * MathF.Sin(rot) + (lz - .5f) * MathF.Cos(rot));

        var p00 = R(0, 0);
        var p10 = R(1, 0);
        var p11 = R(1, 1);
        var p01 = R(0, 1);

        // Height from each corner's rotated world position, so slopes keep a clean low and high edge
        float Height(Vector2 p) => shape switch
        {
            BlockRail.ASCEND_N or BlockRail.ASCEND_S => p.Y - z < 0.5f ? yN : yS,
            BlockRail.ASCEND_E or BlockRail.ASCEND_W => p.X - x < 0.5f ? yW : yE,
            _ => y + THICKNESS,
        };

        float y00 = Height(p00), y10 = Height(p10), y11 = Height(p11), y01 = Height(p01);

        AddVertexRgb(verts, p00.X, y00, p00.Y, sl, blR, blG, blB, 1f, 0, 1, 0, tex.TopLeft.X, tex.TopLeft.Y);
        AddVertexRgb(verts, p11.X, y11, p11.Y, sl, blR, blG, blB, 1f, 0, 1, 0, tex.BottomRight.X, tex.BottomRight.Y);
        AddVertexRgb(verts, p10.X, y10, p10.Y, sl, blR, blG, blB, 1f, 0, 1, 0, tex.BottomRight.X, tex.TopLeft.Y);
        AddVertexRgb(verts, p00.X, y00, p00.Y, sl, blR, blG, blB, 1f, 0, 1, 0, tex.TopLeft.X, tex.TopLeft.Y);
        AddVertexRgb(verts, p01.X, y01, p01.Y, sl, blR, blG, blB, 1f, 0, 1, 0, tex.TopLeft.X, tex.BottomRight.Y);
        AddVertexRgb(verts, p11.X, y11, p11.Y, sl, blR, blG, blB, 1f, 0, 1, 0, tex.BottomRight.X, tex.BottomRight.Y);
    }
}