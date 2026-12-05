using DCI.Terrain.Blocks;

namespace DCI.Terrain;

internal static partial class ChunkMeshBuilder
{
/// <summary>Foliage: two double sided diagonal quads in an X, never culled against neighbours</summary>
    internal static void AddCross(List<ChunkVertex> verts, float x, float y, float z, BlockType block, byte metadata,
        FaceLight light, float tintR = 1f, float tintG = 1f, float tintB = 1f)
    {
        var (sl, blR, blG, blB) = light;
        const float fs = 0.9f;

        const float nx = 0, ny = 1, nz = 0;

        var texCoords = BlockRegistry.Get(block).GetSideTexture(metadata);
        float u0 = texCoords.TopLeft.X, v0 = texCoords.TopLeft.Y;
        float u1 = texCoords.BottomRight.X, v1 = texCoords.BottomRight.Y;

        float x1 = x + 1, y1 = y + 1, z1 = z + 1;

        AddVertexRgb(verts, x, y, z, sl, blR, blG, blB, fs, nx, ny, nz, u0, v0, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x1, y, z1, sl, blR, blG, blB, fs, nx, ny, nz, u1, v0, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x1, y1, z1, sl, blR, blG, blB, fs, nx, ny, nz, u1, v1, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x, y, z, sl, blR, blG, blB, fs, nx, ny, nz, u0, v0, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x1, y1, z1, sl, blR, blG, blB, fs, nx, ny, nz, u1, v1, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x, y1, z, sl, blR, blG, blB, fs, nx, ny, nz, u0, v1, tintR: tintR, tintG: tintG,
            tintB: tintB);

        AddVertexRgb(verts, x, y, z, sl, blR, blG, blB, fs, nx, ny, nz, u0, v0, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x, y1, z, sl, blR, blG, blB, fs, nx, ny, nz, u0, v1, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x1, y1, z1, sl, blR, blG, blB, fs, nx, ny, nz, u1, v1, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x, y, z, sl, blR, blG, blB, fs, nx, ny, nz, u0, v0, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x1, y1, z1, sl, blR, blG, blB, fs, nx, ny, nz, u1, v1, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x1, y, z1, sl, blR, blG, blB, fs, nx, ny, nz, u1, v0, tintR: tintR, tintG: tintG,
            tintB: tintB);

        AddVertexRgb(verts, x1, y, z, sl, blR, blG, blB, fs, nx, ny, nz, u0, v0, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x, y, z1, sl, blR, blG, blB, fs, nx, ny, nz, u1, v0, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x, y1, z1, sl, blR, blG, blB, fs, nx, ny, nz, u1, v1, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x1, y, z, sl, blR, blG, blB, fs, nx, ny, nz, u0, v0, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x, y1, z1, sl, blR, blG, blB, fs, nx, ny, nz, u1, v1, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x1, y1, z, sl, blR, blG, blB, fs, nx, ny, nz, u0, v1, tintR: tintR, tintG: tintG,
            tintB: tintB);

        AddVertexRgb(verts, x1, y, z, sl, blR, blG, blB, fs, nx, ny, nz, u0, v0, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x1, y1, z, sl, blR, blG, blB, fs, nx, ny, nz, u0, v1, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x, y1, z1, sl, blR, blG, blB, fs, nx, ny, nz, u1, v1, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x1, y, z, sl, blR, blG, blB, fs, nx, ny, nz, u0, v0, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x, y1, z1, sl, blR, blG, blB, fs, nx, ny, nz, u1, v1, tintR: tintR, tintG: tintG,
            tintB: tintB);
        AddVertexRgb(verts, x, y, z1, sl, blR, blG, blB, fs, nx, ny, nz, u1, v0, tintR: tintR, tintG: tintG,
            tintB: tintB);
    }
}