using DCI.Terrain;

namespace DCI.Items;

/// <summary>An immutable count of one block or item; the With helpers return changed copies.</summary>
public readonly struct ItemStack : IEquatable<ItemStack>
{
    public readonly bool IsBlock;

    public readonly BlockType Block;

    public readonly ItemType Item;

    public readonly int Count;

    public readonly int Durability;

    public readonly byte Metadata;

    public readonly int ExtraData;

    private ItemStack(bool isBlock, BlockType block, ItemType item, int count, int durability, byte metadata, int extraData)
    {
        IsBlock = isBlock;
        Block = block;
        Item = item;
        Count = count;
        Durability = durability;
        Metadata = metadata;
        ExtraData = extraData;
    }

    public static ItemStack FromBlock(BlockType b, int count = 1, byte metadata = 0) => new(true, b, default, count, -1, metadata, 0);

    public static ItemStack FromItem(ItemType i, int count = 1, int extraData = 0)
    {
        var def = ItemRegistry.Get(i);
        int dur = def.MaxDurability > 0 ? def.MaxDurability : -1;
        return new(false, default, i, count, dur, 0, extraData);
    }

    public ItemStack WithCount(int count) => new(IsBlock, Block, Item, count, Durability, Metadata, ExtraData);

    public ItemStack WithDurability(int value) => new(IsBlock, Block, Item, Count, value, Metadata, ExtraData);

    public ItemStack WithMetadata(byte value) => new(IsBlock, Block, Item, Count, Durability, value, ExtraData);

    public bool HasDurability => !IsBlock && Durability >= 0;

    public Vector3 IconTint => IsBlock ? Rendering.HeldBlockShape.Tint(Block, Metadata) : ItemRegistry.Get(Item).IconTint;

    /// <summary>Count and durability don't affect stacking; metadata does for blocks (wool colours), and ExtraData for maps</summary>
    public bool Equals(ItemStack other) =>
        IsBlock == other.IsBlock &&
        (!IsBlock || (Block == other.Block && Metadata == other.Metadata)) &&
        (IsBlock || (Item == other.Item && (Item != ItemType.Map || ExtraData == other.ExtraData)));

    public override bool Equals(object? obj) => obj is ItemStack s && Equals(s);
    public override int GetHashCode() => HashCode.Combine(IsBlock ? Block.GetHashCode() : Item.GetHashCode(), Metadata);
    public static bool operator ==(ItemStack a, ItemStack b) => a.Equals(b);
    public static bool operator !=(ItemStack a, ItemStack b) => !a.Equals(b);
}