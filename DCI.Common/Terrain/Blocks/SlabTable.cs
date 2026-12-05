namespace DCI.Terrain.Blocks;

public static class SlabTable
{
    private static readonly (BlockType Single, BlockType Double)[] Pairs =
    [
        (BlockType.Stoneslab, BlockType.DoubleStoneslab),
        (BlockType.WoodSlab, BlockType.DoubleWoodSlab),
        (BlockType.SandstoneSlab, BlockType.DoubleSandstoneSlab),
        (BlockType.CobbleSlab, BlockType.DoubleCobbleSlab),
    ];

    public static bool IsSingle(BlockType t, out BlockType doubled)
    {
        foreach (var (single, dbl) in Pairs)
        {
            if (single == t)
            {
                doubled = dbl;
                return true;
            }
        }

        doubled = BlockType.Air;
        return false;
    }

    public static bool IsDouble(BlockType t, out BlockType single)
    {
        foreach (var (s, dbl) in Pairs)
        {
            if (dbl == t)
            {
                single = s;
                return true;
            }
        }

        single = BlockType.Air;
        return false;
    }
}