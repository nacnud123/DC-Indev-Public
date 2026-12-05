using DCI.BlockEntities;
using DCI.Items;

namespace DCI.Terrain.Infinite;

/// <summary>Fills a dungeon chest the first time it's opened; dungeon chests carry UNLOOTED_BIT.</summary>
public static class DungeonLoot
{
    public const int UNLOOTED_BIT = 4;

    /// <summary>(item, min, max, weight). A slot picks by weight, so rarer things have small weights.</summary>
    private static readonly (ItemType Item, int Min, int Max, int Weight)[] Table =
    [
        (ItemType.IronBar, 1, 4, 10),
        (ItemType.Bread, 1, 1, 10),
        (ItemType.Wheat, 1, 4, 10),
        (ItemType.Sulfur, 1, 4, 10),
        (ItemType.String, 1, 4, 10),
        (ItemType.Bucket, 1, 1, 10),
        (ItemType.VoltiteDust, 1, 4, 10),
        (ItemType.Coal, 1, 4, 10),
        (ItemType.Bone, 1, 4, 10),
        (ItemType.Seeds, 1, 4, 10),
        (ItemType.GoldBar, 1, 2, 5),
        (ItemType.Saddle, 1, 1, 10),
        (ItemType.RecordRain, 1, 1, 4),
        (ItemType.RecordCruise, 1, 1, 4),
        (ItemType.BrownDye, 1, 1, 10),
        (ItemType.GoldenApple, 1, 1, 1),
    ];

    private static readonly int TotalWeight = Table.Sum(t => t.Weight);

    public static void FillIfNeeded(World world, Vector3i pos, ChestData chest)
    {
        // Minecart cargo also opens through OpenChest with a key that isn't a world position
        if (world.GetBlock(pos.X, pos.Y, pos.Z) != BlockType.Chest)
            return;

        int meta = world.GetMetadata(pos.X, pos.Y, pos.Z);
        if ((meta & UNLOOTED_BIT) == 0)
            return;

        world.SetMetadata(pos.X, pos.Y, pos.Z, (byte)(meta & ~UNLOOTED_BIT));
        world.SetChunkAsModified(pos.X, pos.Y, pos.Z);

        var rng = new Random(LootSeed(world.Seed, pos));
        for (int i = 0; i < 8; i++)
        {
            int roll = rng.Next(TotalWeight);
            foreach (var (item, min, max, weight) in Table)
            {
                if ((roll -= weight) >= 0)
                    continue;

                chest.SetSlot(rng.Next(ChestData.CHEST_SLOTS), ItemStack.FromItem(item, rng.Next(min, max + 1)));
                break;
            }
        }
    }

    /// <summary>Not HashCode.Combine: that is randomised per process, so the same chest would roll differently after a restart.</summary>
    private static int LootSeed(int seed, Vector3i pos)
    {
        unchecked
        {
            int h = seed;
            h = h * 31 + pos.X * (int)0x9E3779B1;
            h = h * 31 + pos.Y * (int)0xC2B2AE35;
            h = h * 31 + pos.Z * (int)0x85EBCA6B;
            return h;
        }
    }
}
