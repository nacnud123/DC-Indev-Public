using DCI.Rendering;
using DCI.Terrain.Blocks;
using DCI.Utils;

namespace DCI.Terrain;

internal static partial class ChunkMeshBuilder
{
    private const float TORCH_SIZE = 2f / 16f;

    private const float TORCH_HEIGHT = 10f / 16f;

    private const float TORCH_OFFSET = 7f / 16f;

    private const float TILT_SIN = 0.3827f;

    private const float TILT_COS = 0.9239f;
    private const float WALL_SHIFT = 0.375f;
    private const float WALL_RAISE = 3f / 16f;
    private const float BASE_Y = 3.5f / 16f;

    /// <summary>Thin pole; facing below zero stands on the floor, 0 to 3 tilts it out from a wall</summary>
    internal static void AddTorch(List<ChunkVertex> verts, float x, float y, float z, BlockType block, FaceLight light,
        int facing = -1)
    {
        var (skyLightNorm, blR, blG, blB) = light;

        var top = BlockRegistry.GetTopTexture(block);
        var bot = BlockRegistry.GetBottomTexture(block);
        var side = BlockRegistry.GetSideTexture(block);

        // Top face recessed slightly below the pole's true top, so the flame/tip reads as sitting inside the pole
        TorchBox(TORCH_OFFSET, 0f, TORCH_OFFSET, TORCH_OFFSET + TORCH_SIZE, TORCH_HEIGHT, TORCH_OFFSET + TORCH_SIZE,
            top, bot, side, topRecess: 0.062f);

        if (block == BlockType.VoltiteTorchLit)
        {
            var hood = UvHelper.FromPartialTile(2, 8, 6, 7, 4, 2);
            const float EPS = 0.001f; // just outside the pole's faces so they don't z fight
            float p0 = x + TORCH_OFFSET - EPS, p1 = x + TORCH_OFFSET + TORCH_SIZE + EPS;
            float q0 = z + TORCH_OFFSET - EPS, q1 = z + TORCH_OFFSET + TORCH_SIZE + EPS;
            float w0x = x + 6f / 16f, w1x = x + 10f / 16f, w0z = z + 6f / 16f, w1z = z + 10f / 16f;
            float h0 = y + 7f / 16f, h1 = y + 9f / 16f;

            // Same corner orders as TorchBox's side faces, so the art faces the same way as the pole's
            FlatQuad(new(w0x, h0, q1), new(w1x, h0, q1), new(w1x, h1, q1), new(w0x, h1, q1), Vector3.UnitZ, 0.8f);
            FlatQuad(new(w1x, h0, q0), new(w0x, h0, q0), new(w0x, h1, q0), new(w1x, h1, q0), -Vector3.UnitZ, 0.8f);
            FlatQuad(new(p1, h0, w1z), new(p1, h0, w0z), new(p1, h1, w0z), new(p1, h1, w1z), Vector3.UnitX, 0.7f);
            FlatQuad(new(p0, h0, w0z), new(p0, h0, w1z), new(p0, h1, w1z), new(p0, h1, w0z), -Vector3.UnitX, 0.7f);

            void FlatQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, float shade) =>
                AddTorchQuad(verts, [Place(a), Place(b), Place(c), Place(d)], normal, hood, skyLightNorm, blR, blG, blB,
                    shade);
        }

        Vector3 Place(Vector3 p) => facing >= 0
            ? RotateWallTorch(p, x + 0.5f, y + BASE_Y, z + 0.5f, facing) + new Vector3(0, WALL_RAISE, 0)
            : p;

        void TorchBox(float lx0, float ly0, float lz0, float lx1, float ly1, float lz1, TextureCoords topTex,
            TextureCoords botTex, TextureCoords sideTex, float topRecess)
        {
            float x0 = x + lx0, x1 = x + lx1, y0 = y + ly0, y1 = y + ly1, z0 = z + lz0, z1 = z + lz1;

            // Fixed corner index order so quad emission below can pick out each face's 4 corners by index
            Vector3[] corners =
            [
                new(x0, y0, z0), new(x0, y0, z1), new(x1, y0, z0), new(x1, y0, z1),
                new(x0, y1, z0), new(x0, y1, z1), new(x1, y1, z0), new(x1, y1, z1)
            ];

            float yTop = y1 - topRecess;
            Vector3[] topFace =
            [
                new(x0, yTop, z0), new(x0, yTop, z1), new(x1, yTop, z0), new(x1, yTop, z1)
            ];

            for (int i = 0; i < corners.Length; i++)
            {
                corners[i] = Place(corners[i]);
            }

            for (int i = 0; i < topFace.Length; i++)
            {
                topFace[i] = Place(topFace[i]);
            }

            AddTorchQuad(verts, [topFace[0], topFace[1], topFace[3], topFace[2]], Vector3.UnitY, topTex, skyLightNorm,
                blR, blG, blB, 1.0f);

            AddTorchQuad(verts, [corners[1], corners[0], corners[2], corners[3]], -Vector3.UnitY, botTex, skyLightNorm,
                blR, blG, blB, 0.5f);

            AddTorchQuad(verts, [corners[1], corners[3], corners[7], corners[5]], Vector3.UnitZ, sideTex, skyLightNorm,
                blR, blG, blB, 0.8f);

            AddTorchQuad(verts, [corners[2], corners[0], corners[4], corners[6]], -Vector3.UnitZ, sideTex, skyLightNorm,
                blR, blG, blB, 0.8f);

            AddTorchQuad(verts, [corners[3], corners[2], corners[6], corners[7]], Vector3.UnitX, sideTex, skyLightNorm,
                blR, blG, blB, 0.7f);

            AddTorchQuad(verts, [corners[0], corners[1], corners[5], corners[4]], -Vector3.UnitX, sideTex, skyLightNorm,
                blR, blG, blB, 0.7f);
        }
    }

    internal static Vector3 TorchFlameOffset(int facing)
    {
        var aboveTip = new Vector3(0.5f, 0.7f, 0.5f);
        return facing >= 0
            ? RotateWallTorch(aboveTip, 0.5f, BASE_Y, 0.5f, facing) + new Vector3(0, WALL_RAISE, 0)
            : aboveTip;
    }

    private static Vector3 RotateWallTorch(Vector3 point, float pivotX, float pivotY, float pivotZ, int facing)
    {
        float lx = point.X - pivotX;
        float ly = point.Y - pivotY;
        float lz = point.Z - pivotZ;

        return facing switch
        {
            0 => new Vector3(pivotX + lx, pivotY + ly * TILT_COS - lz * TILT_SIN,
                pivotZ + ly * TILT_SIN + lz * TILT_COS - WALL_SHIFT),
            1 => new Vector3(pivotX + lx, pivotY + ly * TILT_COS + lz * TILT_SIN,
                pivotZ - ly * TILT_SIN + lz * TILT_COS + WALL_SHIFT),
            2 => new Vector3(pivotX - ly * TILT_SIN + lx * TILT_COS + WALL_SHIFT,
                pivotY + ly * TILT_COS + lx * TILT_SIN, pivotZ + lz),
            3 => new Vector3(pivotX + ly * TILT_SIN + lx * TILT_COS - WALL_SHIFT,
                pivotY + ly * TILT_COS - lx * TILT_SIN, pivotZ + lz),
            _ => point
        };
    }

    private static void AddTorchQuad(List<ChunkVertex> verts, Vector3[] c, Vector3 normal, TextureCoords tex,
        float skyLightNorm, float blockLightR, float blockLightG, float blockLightB, float faceShade)
    {
        float u0 = tex.TopLeft.X, v0 = tex.TopLeft.Y;
        float u1 = tex.BottomRight.X, v1 = tex.BottomRight.Y;

        AddVertexRgb(verts, c[0].X, c[0].Y, c[0].Z, skyLightNorm, blockLightR, blockLightG, blockLightB, faceShade,
            normal.X, normal.Y, normal.Z, u0, v0);
        AddVertexRgb(verts, c[1].X, c[1].Y, c[1].Z, skyLightNorm, blockLightR, blockLightG, blockLightB, faceShade,
            normal.X, normal.Y, normal.Z, u1, v0);
        AddVertexRgb(verts, c[2].X, c[2].Y, c[2].Z, skyLightNorm, blockLightR, blockLightG, blockLightB, faceShade,
            normal.X, normal.Y, normal.Z, u1, v1);
        AddVertexRgb(verts, c[0].X, c[0].Y, c[0].Z, skyLightNorm, blockLightR, blockLightG, blockLightB, faceShade,
            normal.X, normal.Y, normal.Z, u0, v0);
        AddVertexRgb(verts, c[2].X, c[2].Y, c[2].Z, skyLightNorm, blockLightR, blockLightG, blockLightB, faceShade,
            normal.X, normal.Y, normal.Z, u1, v1);
        AddVertexRgb(verts, c[3].X, c[3].Y, c[3].Z, skyLightNorm, blockLightR, blockLightG, blockLightB, faceShade,
            normal.X, normal.Y, normal.Z, u0, v1);
    }
}