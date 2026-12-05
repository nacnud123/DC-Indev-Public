using System.Collections.Generic;
using DCI.Items;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.Saving;

/// <summary>An ItemStack for XML: the type is stored by name, so saves survive enum reordering.</summary>
[Serializable] public class SerializableStack
{
    public bool IsBlock;
    public string Type = "";
    public int Count;
    public byte Metadata;
    public int Durability = -1;
    public int ExtraData;

    public static SerializableStack From(ItemStack s) => new()
    {
        IsBlock = s.IsBlock,
        Type = s.IsBlock ? s.Block.ToString() : s.Item.ToString(),
        Count = s.Count,
        Metadata = s.Metadata,
        Durability = s.IsBlock ? -1 : s.Durability,
        ExtraData = s.IsBlock ? 0 : s.ExtraData
    };

    public ItemStack ToItemStack()
    {
        if (IsBlock && Enum.TryParse<BlockType>(Type, out var block))
            return ItemStack.FromBlock(block, Count, BlockRegistry.Get(block).ItemMetadata(Metadata));
        if (!IsBlock && Enum.TryParse<ItemType>(Type, out var item))
        {
            var stack = ItemStack.FromItem(item, Count, ExtraData).WithMetadata(Metadata);
            return Durability >= 0 ? stack.WithDurability(Durability) : stack;
        }
        return default;
    }
}

/// <summary>Serializable snapshot of a single furnace's position, slot contents, and burn/smelt progress.</summary>
[Serializable] public class SerializableFurnace
{
    public int X, Y, Z;
    public SerializableStack? Input;
    public SerializableStack? Fuel;
    public SerializableStack? Output;
    public int BurnTimeRemaining;
    public int SmeltProgress;
}

/// <summary>A chest's position and its occupied slots (empty ones are left out).</summary>
[Serializable] public class SerializableChest
{
    public int X, Y, Z;
    public List<SerializableChestSlot> Slots = new();
}

/// <summary>One occupied slot of a saved chest, keyed by slot index.</summary>
[Serializable] public class SerializableChestSlot
{
    public int Index;
    public SerializableStack Stack = new();
}

/// <summary>A double chest's position and its occupied slots.</summary>
[Serializable] public class SerializableDoubleChest
{
    public int X, Y, Z;
    public List<SerializableChestSlot> Slots = new();
}

/// <summary>Serializable snapshot of a single sign's position and text lines.</summary>
[Serializable] public class SerializableSign
{
    public int X, Y, Z;
    public string[] Lines = new string[4];
}

[Serializable] public class SerializableDispenser
{
    public int X, Y, Z;
    public List<SerializableChestSlot> Slots = new();
}

/// <summary>Root of block_entities.xml, written and read by BlockEntityManager.</summary>
[Serializable] public class BlockEntityFile
{
    public List<SerializableFurnace> Furnaces = new();
    public List<SerializableChest> Chests = new();
    public List<SerializableDoubleChest> DoubleChests = new();
    public List<SerializableSign> Signs = new();
    public List<SerializableDispenser> Dispensers = new();  
}