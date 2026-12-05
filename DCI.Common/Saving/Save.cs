using DCI.Terrain;

namespace DCI.Saving;

/// <summary>A chunk's blocks as a readable string array, for structure import and export.</summary>
[Serializable] public class Save
{
    public string[] FlatBlocks;
    public int SizeX, SizeY, SizeZ;
    public List<KeyValuePair<int, int>> Seed = new();

    public Save() { } // required for XML/JSON deserialization

    /// <summary>Copies a whole chunk's block names into a flat array, indexed x + width*(y + height*z).</summary>
    public Save(Chunk chunk)
    {
        SizeX = Chunk.WIDTH;
        SizeY = Chunk.HEIGHT;
        SizeZ = Chunk.DEPTH;
        FlatBlocks = new string[Chunk.WIDTH * Chunk.HEIGHT * Chunk.DEPTH];

        for (int x = 0; x < Chunk.WIDTH; x++)
        {
            for(int y = 0; y < Chunk.HEIGHT; y++)
            {
                for(int z = 0; z < Chunk.DEPTH; z++)
                {
                    int index = x + Chunk.WIDTH * (y + Chunk.HEIGHT * z);
                    FlatBlocks[index] = chunk.GetBlock(x, y, z).ToString();
                }
            }
        }
    }

    public string[,,] To3DArray()
    {
        var result = new string[SizeX, SizeY, SizeZ];
        for (int x = 0; x < SizeX; x++)
        {
            for (int y = 0; y < SizeY; y++)
            {
                for (int z = 0; z < SizeZ; z++)
                {
                    int index = x + SizeX * (y + SizeY * z);
                    result[x, y, z] = FlatBlocks[index];
                }
            }
        }
        return result;
    }
}
