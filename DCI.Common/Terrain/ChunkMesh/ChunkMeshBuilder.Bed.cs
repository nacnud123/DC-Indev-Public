using DCI.Terrain.Blocks.Interaction;

namespace DCI.Terrain;

internal static partial class ChunkMeshBuilder
{
    internal static void AddBed(List<ChunkVertex> verts, float x, float y, float z, int meta,
        FaceLight light)
    {

        bool isHead = (meta & 8) != 0;
        var (fx, fz) = BlockBed.FacingOffset(meta);

        var topT = isHead ? BlockBed.HeadTopTex : BlockBed.FootTopTex;
        var sideUv = new FaceUv(isHead ? BlockBed.HeadSideTex : BlockBed.FootSideTex);
        var endUv = new FaceUv(isHead ? BlockBed.HeadEndTex : BlockBed.FootEndTex);

        int outX = isHead ? -fx : fx;
        int outZ = isHead ? -fz : fz;
        bool alongX = fx != 0;

        const float TOP_Y = 9f / 16f;
        var min = new Vector3(x, y, z);
        var max = new Vector3(x + 1f, y + TOP_Y, z + 1f);

        void Wall(Chunk.Face face, in FaceUv uv, bool mirror) =>
            AddBoxFace(verts, min, max, face, Upright(uv with { FlipU = mirror }, face), light);

        // Three walls, skipping the seam with the other half
        bool mirrorLongSides = alongX ? fx > 0 : fz > 0;
        if (alongX)
        {
            Wall(outX > 0 ? Chunk.Face.Right : Chunk.Face.Left, endUv, mirror: false);
            Wall(Chunk.Face.Back, sideUv, mirrorLongSides);
            Wall(Chunk.Face.Front, sideUv, mirrorLongSides);
        }
        else
        {
            Wall(outZ > 0 ? Chunk.Face.Front : Chunk.Face.Back, endUv, mirror: false);
            Wall(Chunk.Face.Left, sideUv, mirrorLongSides);
            Wall(Chunk.Face.Right, sideUv, mirrorLongSides);
        }

        AddBoxFace(verts, min with { Y = y + .12f }, max, Chunk.Face.Bottom, new FaceUv(BlockBed.BottomTexture), light);

        // Top surface: U and V swap when the bed runs along X, and flip so the pattern faces this half's outward end
        float outwardLocal = alongX ? (outX > 0 ? 1f : 0f) : (outZ > 0 ? 1f : 0f);

        Vector2 TopUv(float lx, float lz)
        {
            float length = alongX ? lx : lz;
            float width = alongX ? lz : lx;
            float v = outwardLocal > 0.5f ? 1f - length : length;
            return new Vector2(topT.TopLeft.X + width * (topT.BottomRight.X - topT.TopLeft.X),
                topT.TopLeft.Y + v * (topT.BottomRight.Y - topT.TopLeft.Y));
        }

        void TopVertex(float lx, float lz)
        {
            var uv = TopUv(lx, lz);
            AddVertexRgb(verts, x + lx, max.Y - .25f, z + lz, light.Sky, light.R, light.G, light.B, 1.0f, 0, 1, 0, uv.X,
                uv.Y);
        }

        TopVertex(0, 0);
        TopVertex(1, 1);
        TopVertex(1, 0);
        TopVertex(0, 0);
        TopVertex(0, 1);
        TopVertex(1, 1);
    }
}