using DCI.Terrain.Blocks;

namespace DCI.Terrain;

internal static partial class ChunkMeshBuilder
{
    /// <summary>Ladder: a single quad just off the wall it hangs on (facing 1 north, 2 south, 3 east, 4 west)</summary>
    internal static void AddLadder(List<ChunkVertex> verts, float x, float y, float z, int facing,
        FaceLight light)
    {
        const float THICK = 1f / 16f;

        // The room facing side of a thin box against the wall
        var (min, max, face) = facing switch
        {
            1 => (new Vector3(x, y, z), new Vector3(x + 1f, y + 1f, z + THICK), Chunk.Face.Front),
            2 => (new Vector3(x, y, z + 1f - THICK), new Vector3(x + 1f, y + 1f, z + 1f), Chunk.Face.Back),
            3 => (new Vector3(x + 1f - THICK, y, z), new Vector3(x + 1f, y + 1f, z + 1f), Chunk.Face.Left),
            _ => (new Vector3(x, y, z), new Vector3(x + THICK, y + 1f, z + 1f), Chunk.Face.Right),
        };

        AddBoxFace(verts, min, max, face, new FaceUv(BlockRegistry.GetSideTexture(BlockType.Ladder)),
            light);
    }
}