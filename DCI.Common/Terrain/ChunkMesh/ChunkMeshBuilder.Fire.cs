using DCI.Terrain.Blocks;

namespace DCI.Terrain;

internal static partial class ChunkMeshBuilder
{
    /// <summary>Fire on a solid base is 8 crossed quads; without one it leans panels against flammable sides, plus an X cap if flammable above</summary>
    internal static void AddFire(List<ChunkVertex> verts, float x, float y, float z, BlockType block, FaceLight light,
        bool hasSolidBase, bool flammableNegX, bool flammablePosX, bool flammableNegZ, bool flammablePosZ,
        bool flammableAbove)
    {
        var (sl, blR, blG, blB) = light;
        const float shade = 0.9f;
        const float fireHeight = 1.4f;
        const float yBase = 1f / 16f;

        var tex = BlockRegistry.GetSideTexture(block);
        float u0 = tex.TopLeft.X, v0 = tex.TopLeft.Y;
        float u1 = tex.BottomRight.X, v1 = tex.BottomRight.Y;

        if (!hasSolidBase)
        {
            float yBot = y + yBase;
            float yTop = y + fireHeight + yBase;

            if (flammableNegX)
            {
                AddFireQuadDoubleSided(verts, sl, blR, blG, blB, shade,
                    new Vector3(x, yBot, z), new Vector3(x, yBot, z + 1),
                    new Vector3(x + 0.2f, yTop, z + 1), new Vector3(x + 0.2f, yTop, z),
                    u0, v0, u1, v1);
            }

            if (flammablePosX)
            {
                AddFireQuadDoubleSided(verts, sl, blR, blG, blB, shade,
                    new Vector3(x + 1, yBot, z + 1), new Vector3(x + 1, yBot, z),
                    new Vector3(x + 0.8f, yTop, z), new Vector3(x + 0.8f, yTop, z + 1),
                    u0, v0, u1, v1);
            }

            if (flammableNegZ)
            {
                AddFireQuadDoubleSided(verts, sl, blR, blG, blB, shade,
                    new Vector3(x + 1, yBot, z), new Vector3(x, yBot, z),
                    new Vector3(x, yTop, z + 0.2f), new Vector3(x + 1, yTop, z + 0.2f),
                    u0, v0, u1, v1);
            }

            if (flammablePosZ)
            {
                AddFireQuadDoubleSided(verts, sl, blR, blG, blB, shade,
                    new Vector3(x, yBot, z + 1), new Vector3(x + 1, yBot, z + 1),
                    new Vector3(x + 1, yTop, z + 0.8f), new Vector3(x, yTop, z + 0.8f),
                    u0, v0, u1, v1);
            }

            if (flammableAbove)
            {
                AddFireXCap(verts, x, z, y, sl, blR, blG, blB, shade, u0, v0, u1, v1);
            }
        }
        else
        {
            AddFireQuadDoubleSided(verts, sl, blR, blG, blB, shade,
                new Vector3(x + 0.7f, y, z),
                new Vector3(x + 0.7f, y, z + 1),
                new Vector3(x + 0.2f, y + fireHeight, z + 1),
                new Vector3(x + 0.2f, y + fireHeight, z),
                u0, v0, u1, v1);
            AddFireQuadDoubleSided(verts, sl, blR, blG, blB, shade,
                new Vector3(x + 0.3f, y, z + 1),
                new Vector3(x + 0.3f, y, z),
                new Vector3(x + 0.8f, y + fireHeight, z),
                new Vector3(x + 0.8f, y + fireHeight, z + 1),
                u1, v0, u0, v1);

            AddFireQuadDoubleSided(verts, sl, blR, blG, blB, shade,
                new Vector3(x, y, z + 0.7f),
                new Vector3(x + 1, y, z + 0.7f),
                new Vector3(x + 1, y + fireHeight, z + 0.2f),
                new Vector3(x, y + fireHeight, z + 0.2f),
                u0, v0, u1, v1);
            AddFireQuadDoubleSided(verts, sl, blR, blG, blB, shade,
                new Vector3(x + 1, y, z + 0.3f),
                new Vector3(x, y, z + 0.3f),
                new Vector3(x, y + fireHeight, z + 0.8f),
                new Vector3(x + 1, y + fireHeight, z + 0.8f),
                u1, v0, u0, v1);

            AddFireQuadDoubleSided(verts, sl, blR, blG, blB, shade,
                new Vector3(x, y, z),
                new Vector3(x, y, z + 1),
                new Vector3(x + 0.1f, y + fireHeight, z + 1),
                new Vector3(x + 0.1f, y + fireHeight, z),
                u0, v0, u1, v1);
            AddFireQuadDoubleSided(verts, sl, blR, blG, blB, shade,
                new Vector3(x + 1, y, z + 1),
                new Vector3(x + 1, y, z),
                new Vector3(x + 0.9f, y + fireHeight, z),
                new Vector3(x + 0.9f, y + fireHeight, z + 1),
                u1, v0, u0, v1);

            AddFireQuadDoubleSided(verts, sl, blR, blG, blB, shade,
                new Vector3(x + 1, y, z),
                new Vector3(x, y, z),
                new Vector3(x, y + fireHeight, z + 0.1f),
                new Vector3(x + 1, y + fireHeight, z + 0.1f),
                u0, v0, u1, v1);
            AddFireQuadDoubleSided(verts, sl, blR, blG, blB, shade,
                new Vector3(x, y, z + 1),
                new Vector3(x + 1, y, z + 1),
                new Vector3(x + 1, y + fireHeight, z + 0.9f),
                new Vector3(x, y + fireHeight, z + 0.9f),
                u1, v0, u0, v1);
        }
    }

    private static void AddFireQuadDoubleSided(List<ChunkVertex> verts, float sl, float blR, float blG, float blB,
        float shade, Vector3 bottomLeft, Vector3 bottomRight, Vector3 topRight, Vector3 topLeft,
        float u0, float v0, float u1, float v1)
    {
        Vector3 n = Vector3.UnitY;

        AddVertexRgb(verts, bottomLeft.X, bottomLeft.Y, bottomLeft.Z, sl, blR, blG, blB, shade, n.X, n.Y, n.Z, u0, v0);
        AddVertexRgb(verts, bottomRight.X, bottomRight.Y, bottomRight.Z, sl, blR, blG, blB, shade, n.X, n.Y, n.Z, u1,
            v0);
        AddVertexRgb(verts, topRight.X, topRight.Y, topRight.Z, sl, blR, blG, blB, shade, n.X, n.Y, n.Z, u1, v1);
        AddVertexRgb(verts, bottomLeft.X, bottomLeft.Y, bottomLeft.Z, sl, blR, blG, blB, shade, n.X, n.Y, n.Z, u0, v0);
        AddVertexRgb(verts, topRight.X, topRight.Y, topRight.Z, sl, blR, blG, blB, shade, n.X, n.Y, n.Z, u1, v1);
        AddVertexRgb(verts, topLeft.X, topLeft.Y, topLeft.Z, sl, blR, blG, blB, shade, n.X, n.Y, n.Z, u0, v1);

        AddVertexRgb(verts, bottomLeft.X, bottomLeft.Y, bottomLeft.Z, sl, blR, blG, blB, shade, n.X, n.Y, n.Z, u0, v0);
        AddVertexRgb(verts, topLeft.X, topLeft.Y, topLeft.Z, sl, blR, blG, blB, shade, n.X, n.Y, n.Z, u0, v1);
        AddVertexRgb(verts, topRight.X, topRight.Y, topRight.Z, sl, blR, blG, blB, shade, n.X, n.Y, n.Z, u1, v1);
        AddVertexRgb(verts, bottomLeft.X, bottomLeft.Y, bottomLeft.Z, sl, blR, blG, blB, shade, n.X, n.Y, n.Z, u0, v0);
        AddVertexRgb(verts, topRight.X, topRight.Y, topRight.Z, sl, blR, blG, blB, shade, n.X, n.Y, n.Z, u1, v1);
        AddVertexRgb(verts, bottomRight.X, bottomRight.Y, bottomRight.Z, sl, blR, blG, blB, shade, n.X, n.Y, n.Z, u1,
            v0);
    }

    private static void AddFireXCap(List<ChunkVertex> verts, float x, float z, float y, float sl, float blR, float blG,
        float blB, float shade, float u0, float v0, float u1, float v1)
    {
        float yTop = y + 1.4f + 1f / 16f;
        float yBot = y + 1f / 16f;

        AddFireQuadDoubleSided(verts, sl, blR, blG, blB, shade,
            new Vector3(x, yBot, z),
            new Vector3(x + 1, yBot, z + 1),
            new Vector3(x + 1, yTop, z + 1),
            new Vector3(x, yTop, z),
            u0, v0, u1, v1);

        AddFireQuadDoubleSided(verts, sl, blR, blG, blB, shade,
            new Vector3(x + 1, yBot, z),
            new Vector3(x, yBot, z + 1),
            new Vector3(x, yTop, z + 1),
            new Vector3(x + 1, yTop, z),
            u0, v0, u1, v1);
    }
}