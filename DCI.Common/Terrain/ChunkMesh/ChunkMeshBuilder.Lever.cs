using DCI.Rendering;
using DCI.Terrain.Blocks;
using DCI.Utils;

namespace DCI.Terrain;

internal static partial class ChunkMeshBuilder
{
    private const float LEVER_BASE_HALF_WIDTH = 3f / 16f;

    private const float LEVER_BASE_HALF_LENGTH = 4f / 16f;
    private const float LEVER_BASE_HEIGHT = 3f / 16f;
    private const float LEVER_HANDLE_HALF = 1f / 16f;
    private const float LEVER_HANDLE_LENGTH = 10f / 16f;
    private const float LEVER_TILT = 40f * MathF.PI / 180f;
    private const float LEVER_FLOOR_PIVOT = 2f / 16f;
    private const float LEVER_WALL_DROP = 6f / 16f;

    internal static void AddLever(List<ChunkVertex> verts, float x, float y, float z, BlockType block, FaceLight light,
        bool isOn, int facing = -1)
    {
        var (sl, blR, blG, blB) = light;
        var baseTex = BlockRegistry.GetSideTexture(BlockType.CobbleStone);
        var handleTop = UvHelper.FromPartialTile(3, 7, 7, 7, 2, 2);
        var handleSide = UvHelper.FromPartialTile(3, 7, 7, 0, 2, 10);

        // Base plate, standing upright against the wall when wall mounted (0 north, 1 south, 2 east, 3 west)
        float w = LEVER_BASE_HALF_WIDTH, l = LEVER_BASE_HALF_LENGTH, d = LEVER_BASE_HEIGHT;
        var (bx0, by0, bz0, bx1, by1, bz1) = facing switch
        {
            0 => (.5f - w, .5f - l, 0f, .5f + w, .5f + l, d),
            1 => (.5f - w, .5f - l, 1f - d, .5f + w, .5f + l, 1f),
            2 => (1f - d, .5f - l, .5f - w, 1f, .5f + l, .5f + w),
            3 => (0f, .5f - l, .5f - w, d, .5f + l, .5f + w),
            _ => (.5f - w, 0f, .5f - l, .5f + w, d, .5f + l),
        };
        AddCroppedBox(verts, x + bx0, y + by0, z + bz0, x + bx1, y + by1, z + bz1, baseTex, light);

        float h = LEVER_HANDLE_HALF, len = LEVER_HANDLE_LENGTH;
        Vector3[] c =
        [
            new(-h, 0, -h), new(-h, 0, h), new(h, 0, -h), new(h, 0, h),
            new(-h, len, -h), new(-h, len, h), new(h, len, -h), new(h, len, h),
        ];

        // Off leans the handle toward +Z, on toward -Z; on a wall that becomes up and down
        float tilt = isOn ? LEVER_TILT : -LEVER_TILT;
        float shift = isOn ? -h : h;
        float wallYaw = facing switch { 0 => MathF.PI, 2 => MathF.PI / 2f, 3 => -MathF.PI / 2f, _ => 0f };

        Vector3 Place(Vector3 v, bool isNormal)
        {
            if (!isNormal)
                v.Z += shift;
            v = LeverRotX(v, tilt);

            if (facing < 0)
                return isNormal ? v : v + new Vector3(x + .5f, y + LEVER_FLOOR_PIVOT, z + .5f);

            if (!isNormal)
                v.Y -= LEVER_WALL_DROP;
            v = LeverRotY(LeverRotX(v, MathF.PI / 2f), wallYaw);
            return isNormal ? v : v + new Vector3(x + .5f, y + .5f, z + .5f);
        }

        for (int i = 0; i < c.Length; i++)
        {
            c[i] = Place(c[i], false);
        }

        void Quad(int a, int b, int e, int f, Vector3 normal, TextureCoords tex, float shade) =>
            AddTorchQuad(verts, [c[a], c[b], c[e], c[f]], Place(normal, true), tex, sl, blR, blG, blB, shade);

        Quad(4, 5, 7, 6, Vector3.UnitY, handleTop, 1.0f);
        Quad(1, 0, 2, 3, -Vector3.UnitY, handleTop, 0.5f);
        Quad(1, 3, 7, 5, Vector3.UnitZ, handleSide, 0.8f);
        Quad(2, 0, 4, 6, -Vector3.UnitZ, handleSide, 0.8f);
        Quad(3, 2, 6, 7, Vector3.UnitX, handleSide, 0.7f);
        Quad(0, 1, 5, 4, -Vector3.UnitX, handleSide, 0.7f);
    }

    private static Vector3 LeverRotX(Vector3 v, float a)
    {
        float c = MathF.Cos(a), s = MathF.Sin(a);
        return new Vector3(v.X, v.Y * c + v.Z * s, v.Z * c - v.Y * s);
    }

    private static Vector3 LeverRotY(Vector3 v, float a)
    {
        float c = MathF.Cos(a), s = MathF.Sin(a);
        return new Vector3(v.X * c + v.Z * s, v.Y, v.Z * c - v.X * s);
    }
}