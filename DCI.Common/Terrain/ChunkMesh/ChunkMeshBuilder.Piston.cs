using DCI.Rendering;
using DCI.Terrain.Voltite;

namespace DCI.Terrain;

internal static partial class ChunkMeshBuilder
{
     /// <summary>Piston base box: front and back get their own full textures, the sides get sideTex rotated along the push axis</summary>
    internal static void AddPistonBaseBox(List<ChunkVertex> verts, float x0, float y0, float z0, float x1, float y1,
        float z1, Direction front, TextureCoords frontTex, TextureCoords backTex, TextureCoords sideTex,
        FaceLight light)
    {
        var back = Directions.Opposite(front);
        var min = new Vector3(x0, y0, z0);
        var max = new Vector3(x1, y1, z1);

        void Face(Chunk.Face face, Direction dir)
        {
            var tex = dir == front ? frontTex : dir == back ? backTex : sideTex;
            bool isSide = dir != front && dir != back;
            int turns = !isSide
                ? 0
                : front switch
                {
                    Direction.Up or Direction.Down => 0,
                    Direction.North or Direction.South => dir is Direction.East or Direction.West ? 1 : 0,
                    _ => 1,
                };
            if (isSide)
            {
                // North's baseline is mirrored on X relative to South, so it needs two extra turns
                if (dir == Direction.North)
                    turns = (turns + 2) & 3;
                // Hardcoded: facing West or North needs all side textures flipped 180 an extra time
                if (front is Direction.West or Direction.North)
                    turns = (turns + 2) & 3;
                // The east side needs an extra half turn when the piston faces north or south
                if (dir == Direction.East && front is Direction.North or Direction.South)
                    turns = (turns + 2) & 3;
                // Hardcoded: facing up, the north side is upside down
                if (front == Direction.Up && dir == Direction.North)
                    turns = (turns + 2) & 3;
                // Hardcoded: facing down, every side but north is upside down
                if (front == Direction.Down && dir != Direction.North)
                    turns = (turns + 2) & 3;
            }

            AddBoxFace(verts, min, max, face, new FaceUv(tex, quarterTurns: turns), light);
        }

        Face(Chunk.Face.Top, Direction.Up);
        Face(Chunk.Face.Bottom, Direction.Down);
        Face(Chunk.Face.Front, Direction.South);
        Face(Chunk.Face.Back, Direction.North);
        Face(Chunk.Face.Right, Direction.East);
        Face(Chunk.Face.Left, Direction.West);
    }
}