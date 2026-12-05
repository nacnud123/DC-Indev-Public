using DCI.Terrain.Blocks.Interaction;

namespace DCI.Terrain;

internal static partial class ChunkMeshBuilder
{
    /// <summary>Post and board, rotated by BlockSign's 16 step metadata; UVs come from the sign texture, not this atlas</summary>
    internal static void AddSign(List<ChunkVertex> verts, float x, float y, float z, int meta,
        FaceLight light,
        float postU0, float postV0, float postU1, float postV1,
        float boardU0, float boardV0, float boardU1, float boardV1,
        float endU0, float endV0, float endU1, float endV1)
    {
        var (sl, blR, blG, blB) = light;
        float u0 = boardU0, v0 = boardV0, u1 = boardU1, v1 = boardV1;
        float eu0 = endU0, ev0 = endV0, eu1 = endU1, ev1 = endV1;

        const float POST_HALF = 1f / 16f;
        AddTileBox(verts, new Vector3(x + .5f - POST_HALF, y, z + .5f - POST_HALF),
            new Vector3(x + .5f + POST_HALF, y + .5f, z + .5f + POST_HALF), new FaceLight(sl, blR, blG, blB),
            new FaceUv(postU0, postV0, postU1, postV1));

        float angle = BlockSign.RotationRadians(meta);
        float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
        float pivotX = x + .5f, pivotZ = z + .5f;

        Vector3 Pt(float lx, float lz, float ly) => new(pivotX + lx * cos - lz * sin, ly, pivotZ + lx * sin + lz * cos);
        Vector3 RotN(float nx, float nz) => new(nx * cos - nz * sin, 0, nx * sin + nz * cos);

        const float HALF_W = 7f / 16f, HALF_T = 1f / 16f;
        float py0 = y + .5f, py1 = y + .9f;

        // w is width, t is thickness, h is height, named to mirror AddBox's x, z and y
        Vector3 w0t0h0 = Pt(-HALF_W, -HALF_T, py0), w0t1h0 = Pt(-HALF_W, HALF_T, py0);
        Vector3 w1t0h0 = Pt(HALF_W, -HALF_T, py0), w1t1h0 = Pt(HALF_W, HALF_T, py0);
        Vector3 w0t0h1 = Pt(-HALF_W, -HALF_T, py1), w0t1h1 = Pt(-HALF_W, HALF_T, py1);
        Vector3 w1t0h1 = Pt(HALF_W, -HALF_T, py1), w1t1h1 = Pt(HALF_W, HALF_T, py1);

        Vector3 nWNeg = RotN(-1, 0), nWPos = RotN(1, 0), nTNeg = RotN(0, -1), nTPos = RotN(0, 1);
        const float shadeW = 0.7f, shadeT = 0.8f;

        void V(Vector3 p, Vector3 n, float shade, float uu, float vv) =>
            AddVertexRgb(verts, p.X, p.Y, p.Z, sl, blR, blG, blB, shade, n.X, n.Y, n.Z, uu, vv);

        V(w0t0h0, nWNeg, shadeW, eu0, ev1);
        V(w0t1h1, nWNeg, shadeW, eu1, ev0);
        V(w0t0h1, nWNeg, shadeW, eu0, ev0);
        V(w0t0h0, nWNeg, shadeW, eu0, ev1);
        V(w0t1h0, nWNeg, shadeW, eu1, ev1);
        V(w0t1h1, nWNeg, shadeW, eu1, ev0);
        V(w1t0h0, nWPos, shadeW, eu0, ev1);
        V(w1t0h1, nWPos, shadeW, eu0, ev0);
        V(w1t1h1, nWPos, shadeW, eu1, ev0);
        V(w1t0h0, nWPos, shadeW, eu0, ev1);
        V(w1t1h1, nWPos, shadeW, eu1, ev0);
        V(w1t1h0, nWPos, shadeW, eu1, ev1);
        V(w0t0h0, nTNeg, shadeT, u0, v1);
        V(w1t0h1, nTNeg, shadeT, u1, v0);
        V(w1t0h0, nTNeg, shadeT, u1, v1);
        V(w0t0h0, nTNeg, shadeT, u0, v1);
        V(w0t0h1, nTNeg, shadeT, u0, v0);
        V(w1t0h1, nTNeg, shadeT, u1, v0);
        V(w0t1h0, nTPos, shadeT, u0, v1);
        V(w1t1h0, nTPos, shadeT, u1, v1);
        V(w1t1h1, nTPos, shadeT, u1, v0);
        V(w0t1h0, nTPos, shadeT, u0, v1);
        V(w1t1h1, nTPos, shadeT, u1, v0);
        V(w0t1h1, nTPos, shadeT, u0, v0);

        Vector3 nYNeg = new(0, -1, 0), nYPos = new(0, 1, 0);
        const float shadeYNeg = 0.5f, shadeYPos = 1.0f;

        V(w0t0h0, nYNeg, shadeYNeg, u0, v1);
        V(w1t0h0, nYNeg, shadeYNeg, u1, v1);
        V(w1t1h0, nYNeg, shadeYNeg, u1, v0);
        V(w0t0h0, nYNeg, shadeYNeg, u0, v1);
        V(w1t1h0, nYNeg, shadeYNeg, u1, v0);
        V(w0t1h0, nYNeg, shadeYNeg, u0, v0);
        V(w0t0h1, nYPos, shadeYPos, u0, v1);
        V(w1t1h1, nYPos, shadeYPos, u1, v0);
        V(w1t0h1, nYPos, shadeYPos, u1, v1);
        V(w0t0h1, nYPos, shadeYPos, u0, v1);
        V(w0t1h1, nYPos, shadeYPos, u0, v0);
        V(w1t1h1, nYPos, shadeYPos, u1, v0);
    }

    /// <summary>Wall sign board between y+0.3 and y+0.7 (facing 1 north, 2 south, 3 east, 4 west); broad faces get boardUv, the rest endUv</summary>
    internal static void AddWallSign(List<ChunkVertex> verts, float x, float y, float z, int facing,
        FaceLight light,
        float boardU0, float boardV0, float boardU1, float boardV1,
        float endU0, float endV0, float endU1, float endV1)
    {
        var board = new FaceUv(boardU0, boardV0, boardU1, boardV1);
        var end = new FaceUv(endU0, endV0, endU1, endV1);

        const float THICK = 1f / 16f;
        float y0 = y + 0.3f, y1 = y + 0.7f;

        var (x0, z0, x1, z1) = facing switch
        {
            1 => (x, z, x + 1f, z + THICK),
            2 => (x, z + 1f - THICK, x + 1f, z + 1f),
            3 => (x + 1f - THICK, z, x + 1f, z + 1f),
            _ => (x, z, x + THICK, z + 1f),
        };

        var (negX, posX, negZ, posZ) = facing switch
        {
            1 => (end, end, end, board),
            2 => (end, end, board, end),
            3 => (board, end, end, end),
            _ => (end, board, end, end),
        };

        AddTileBox(verts, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1),
            light,
            front: posZ, back: negZ, top: end, bottom: end, right: posX, left: negX);
    }
}