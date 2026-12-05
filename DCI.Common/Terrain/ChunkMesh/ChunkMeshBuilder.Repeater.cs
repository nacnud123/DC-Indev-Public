using DCI.Rendering;
using DCI.Terrain.Blocks;
using DCI.Terrain.Blocks.Voltite;

namespace DCI.Terrain;

internal static partial class ChunkMeshBuilder
{
    private const float REPEATER_SLAB_HEIGHT = 2f / 16f;
    private const float REPEATER_NUB_SIZE = TORCH_SIZE;
    private const float REPEATER_NUB_HEIGHT = 5f / 16f;
    private const float REPEATER_INPUT_OFFSET = -0.25f;

    private static readonly float[] REPEATER_SLIDER_OFFSET = [-0.0625f, 0.0625f, 0.1875f, 0.3125f];

    internal static void AddRepeater(List<ChunkVertex> verts, float x, float y, float z, BlockType block,
        FaceLight light, int facing, int delayTier)
    {
        var (sl, blR, blG, blB) = light;

        var sideTex = BlockRegistry.GetSideTexture(block);
        var topTex = BlockRegistry.GetTopTexture(block);

        AddCroppedBox(verts, x, y, z, x + 1, y + REPEATER_SLAB_HEIGHT, z + 1, sideTex, light);

        float ty = y + REPEATER_SLAB_HEIGHT;

        // Arrow sits just above the box's top face so it wins the depth test
        float arrowY = ty + 1f / 256f;
        var (uvA, uvB, uvC, uvD) = RotateArrowUv(topTex, facing);
        AddVertexRgb(verts, x, arrowY, z, sl, blR, blG, blB, 1.0f, 0, 1, 0, uvA.X, uvA.Y);
        AddVertexRgb(verts, x, arrowY, z + 1, sl, blR, blG, blB, 1.0f, 0, 1, 0, uvD.X, uvD.Y);
        AddVertexRgb(verts, x + 1, arrowY, z + 1, sl, blR, blG, blB, 1.0f, 0, 1, 0, uvC.X, uvC.Y);
        AddVertexRgb(verts, x, arrowY, z, sl, blR, blG, blB, 1.0f, 0, 1, 0, uvA.X, uvA.Y);
        AddVertexRgb(verts, x + 1, arrowY, z + 1, sl, blR, blG, blB, 1.0f, 0, 1, 0, uvC.X, uvC.Y);
        AddVertexRgb(verts, x + 1, arrowY, z, sl, blR, blG, blB, 1.0f, 0, 1, 0, uvB.X, uvB.Y);

        var (fdx, fdz) = BlockVoltiteRepeater.FrontOffset(facing);

        float inX = x + .5f + fdx * REPEATER_INPUT_OFFSET, inZ = z + .5f + fdz * REPEATER_INPUT_OFFSET;
        AddStraightNub(verts, inX, ty, inZ, sideTex, sl, blR, blG, blB);

        float sideOff = REPEATER_SLIDER_OFFSET[delayTier];
        float slX = x + .5f + fdx * sideOff, slz = z + .5f + fdz * sideOff;
        AddStraightNub(verts, slX, ty, slz, sideTex, sl, blR, blG, blB);
    }

    private static void AddStraightNub(List<ChunkVertex> verts, float cx, float ty, float cz, TextureCoords tex,
        float sl,
        float blR, float blG, float blB)
    {
        float x0 = cx - REPEATER_NUB_SIZE / 2f, x1 = cx + REPEATER_NUB_SIZE / 2f;
        float z0 = cz - REPEATER_NUB_SIZE / 2f, z1 = cz + REPEATER_NUB_SIZE / 2f;
        float y1 = ty + REPEATER_NUB_SIZE;

        Vector3[] c =
        [
            new(x0, ty, z0), new(x0, ty, z1), new(x1, ty, z0), new(x1, ty, z1),
            new(x0, y1, z0), new(x0, y1, z1), new(x1, y1, z0), new(x1, y1, z1),
        ];

        AddTorchQuad(verts, [c[4], c[5], c[7], c[6]], Vector3.UnitY, tex, sl, blR, blG, blB, 1.0f);
        AddTorchQuad(verts, [c[1], c[3], c[7], c[5]], Vector3.UnitZ, tex, sl, blR, blG, blB, 0.8f);
        AddTorchQuad(verts, [c[2], c[0], c[4], c[6]], -Vector3.UnitZ, tex, sl, blR, blG, blB, 0.8f);
        AddTorchQuad(verts, [c[3], c[2], c[6], c[7]], Vector3.UnitX, tex, sl, blR, blG, blB, 0.7f);
        AddTorchQuad(verts, [c[0], c[1], c[5], c[4]], -Vector3.UnitX, tex, sl, blR, blG, blB, 0.7f);
    }

    private static (Vector2, Vector2, Vector2, Vector2) RotateArrowUv(TextureCoords tex, int facing)
    {
        float u0 = tex.TopLeft.X, v0 = tex.TopLeft.Y, u1 = tex.BottomRight.X, v1 = tex.BottomRight.Y;

        return facing switch
        {
            0 => (new(u0, v0), new(u1, v0), new(u1, v1), new(u0, v1)),
            1 => (new(u1, v1), new(u0, v1), new(u0, v0), new(u1, v0)),
            2 => (new(u0, v1), new(u0, v0), new(u1, v0), new(u1, v1)),
            _ => (new(u1, v0), new(u1, v1), new(u0, v1), new(u0, v0)),
        };
    }
}