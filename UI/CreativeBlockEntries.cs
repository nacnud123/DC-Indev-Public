using System.Collections.Generic;
using System.Linq;
using DCI.GameEntity;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.UI;

/// <summary>One block and metadata pair in the block picker, labelled so variants of a type can be told apart.</summary>
public readonly record struct CreativeBlockEntry(Block Block, byte Metadata, string Label);

/// <summary>Builds the block list for CreativeInventoryScreen.</summary>
public static class CreativeBlockEntries
{
    public static List<CreativeBlockEntry> BuildAll()
    {
        var entries = new List<CreativeBlockEntry>();

        foreach (var block in BlockRegistry.GetAll().Where(b => b.ShowInInventory))
        {
            if (block.Type == BlockType.Leaves)
            {
                foreach (TreeShape shape in Enum.GetValues<TreeShape>())
                {
                    entries.Add(new CreativeBlockEntry(block, (byte)shape, $"{block.Name} ({shape})"));
                }
            }
            else if (block.Type == BlockType.Wool)
            {
                foreach (Sheep.WoolColor color in Enum.GetValues<Sheep.WoolColor>())
                {
                    entries.Add(new CreativeBlockEntry(block, (byte)color, $"{color} Wool"));
                }
            }
            else if (block.Type == BlockType.Sapling)
            {
                foreach (TreeShape shape in Enum.GetValues<TreeShape>())
                {
                    entries.Add(new CreativeBlockEntry(block, (byte)shape, block.GetName((byte)shape)));
                }
            }
            else if (block.Type == BlockType.Wood)
            {
                foreach (TreeShape shape in Enum.GetValues<TreeShape>())
                {
                    entries.Add(new CreativeBlockEntry(block, (byte)shape, $"{block.Name} ({shape})"));
                }
            }
            else
            {
                entries.Add(new CreativeBlockEntry(block, 0, block.Name));
            }
        }

        return entries;
    }
}
