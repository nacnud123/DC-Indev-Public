using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DCI.Terrain;

/// <summary>Generation settings per ore: height range, chance, veins per chunk and vein shape.</summary>
public struct OreConfig
{
    public BlockType Type;
    public int MinY;
    public int MaxY;
    public float ChunkChance;
    public int VeinsPerChunk;
    public float MinRadius;
    public float MaxRadius;
    public int MinLength;
    public int MaxLength;
}
