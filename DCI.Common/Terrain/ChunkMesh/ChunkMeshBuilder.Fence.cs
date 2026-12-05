using DCI.Utils;

namespace DCI.Terrain;

internal static partial class ChunkMeshBuilder
{
    internal static void AddFence(List<ChunkVertex> verts, float x, float y, float z, int connect,
        FaceLight light)
    {
        var post = new FaceUv(UvHelper.FromPartialTile(4, 2, 0, 0, 4, 4));
        var rail = new FaceUv(UvHelper.FromPartialTile(4, 2, 0, 4, 6, 2));

        // Centre post from floor to full height, as 4 stacked segments so its crop repeats
        const float PX0 = 6f / 16f, PX1 = 10f / 16f, POST_SEG = 4f / 16f;
        for (int i = 0; i < 4; i++)
        {
            float segY0 = y + i * POST_SEG;
            AddTileBox(verts, new Vector3(x + PX0, segY0, z + PX0), new Vector3(x + PX1, segY0 + POST_SEG, z + PX1),
                light, post);
        }

        const float RAIL_H = 2f / 16f;

        void Rails(float x0, float z0, float x1, float z1)
        {
            AddTileBox(verts, new Vector3(x0, y + 6f / 16f, z0), new Vector3(x1, y + 6f / 16f + RAIL_H, z1), light,
                rail);
            AddTileBox(verts, new Vector3(x0, y + 12f / 16f, z0), new Vector3(x1, y + 12f / 16f + RAIL_H, z1), light,
                rail);
        }

        if ((connect & 1) != 0)
        {
            Rails(x, z + PX0, x + PX0, z + PX1);
        }

        if ((connect & 2) != 0)
        {
            Rails(x + PX1, z + PX0, x + 1f, z + PX1);
        }

        if ((connect & 4) != 0)
        {
            Rails(x + PX0, z, x + PX1, z + PX0);
        }

        if ((connect & 8) != 0)
        {
            Rails(x + PX0, z + PX1, x + PX1, z + 1f);
        }
    }

    private static FaceUv Upright(in FaceUv uv, Chunk.Face face) => face switch
    {
        Chunk.Face.Bottom => uv,
        Chunk.Face.Back or Chunk.Face.Right => uv with { FlipU = !uv.FlipU, FlipV = !uv.FlipV },
        _ => uv with { FlipV = !uv.FlipV },
    };
}