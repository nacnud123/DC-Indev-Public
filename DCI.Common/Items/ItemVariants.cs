using DCI.GameEntity;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Utils;

namespace DCI.Items;

public class BasicItem : Item
{
    private readonly ItemType mType;
    private readonly string mName;
    private readonly TextureCoords mCoords;
    private readonly int mMaxStack;

    public BasicItem(ItemType type, string name, TextureCoords coords, int maxStack = 64)
    {
        mType = type;
        mName = name;
        mCoords = coords;
        mMaxStack = maxStack;
    }

    public override ItemType Type => mType;
    public override string Name => mName;
    public override TextureCoords ItemCoords => mCoords;
    public override int MaxStackSize => mMaxStack;
}

public class FoodItem : Item
{
    private readonly ItemType mType;
    private readonly string mName;
    private readonly TextureCoords mCoords;
    private readonly int mRestore;
    private readonly int mMaxStack;

    public FoodItem(ItemType type, string name, TextureCoords coords, int foodRestore, int maxStack = 1)
    {
        mType = type;
        mName = name;
        mCoords = coords;
        mRestore = foodRestore;
        mMaxStack = maxStack;
    }

    public override ItemType Type => mType;
    public override string Name => mName;
    public override TextureCoords ItemCoords => mCoords;
    public override bool IsFood => true;
    public override int FoodRestore => mRestore;
    public override int MaxStackSize => mMaxStack;

    public override bool OnUseOnEntity(World world, Entity target) =>
        mType is ItemType.RawPork or ItemType.CookedPork && target is Wolf { IsAlive: true } wolf && wolf.TryFeed(mRestore);
}

public class ToolItem : Item
{
    private readonly ItemType mType;
    private readonly string mName;
    private readonly TextureCoords mCoords;
    private readonly ToolType mToolType;
    private readonly ToolTier mTier;

    public ToolItem(ItemType type, string name, TextureCoords coords, ToolType toolType, ToolTier tier)
    {
        mType = type;
        mName = name;
        mCoords = coords;
        mToolType = toolType;
        mTier = tier;
    }

    public override ItemType Type => mType;
    public override string Name => mName;
    public override TextureCoords ItemCoords => mCoords;
    public override ToolType ToolType => mToolType;
    public override ToolTier ToolTier => mTier;
    public override int MaxStackSize => 1;

    public override int MaxDurability => mTier switch
    {
        ToolTier.Wood => 60,
        ToolTier.Stone => 132,
        ToolTier.Iron => 251,
        ToolTier.Gold => 33,
        ToolTier.Diamond => 1562,
        _ => -1
    };

    public override float MiningSpeed => mToolType is ToolType.Sword or ToolType.Hoe ? 1f : mTier switch
    {
        ToolTier.Wood => 2f,
        ToolTier.Stone => 4f,
        ToolTier.Iron => 6f,
        ToolTier.Gold => 12f,
        ToolTier.Diamond => 8f,
        _ => 1f
    };

    public override int AttackDamage => (mToolType, mTier) switch
    {
        (ToolType.Sword, ToolTier.Wood) => 4,
        (ToolType.Sword, ToolTier.Stone) => 5,
        (ToolType.Sword, ToolTier.Iron) => 6,
        (ToolType.Sword, ToolTier.Gold) => 4,
        (ToolType.Sword, ToolTier.Diamond) => 7,
        (ToolType.Pickaxe, ToolTier.Wood) => 2,
        (ToolType.Pickaxe, ToolTier.Stone) => 3,
        (ToolType.Pickaxe, ToolTier.Iron) => 4,
        (ToolType.Pickaxe, ToolTier.Gold) => 2,
        (ToolType.Pickaxe, ToolTier.Diamond) => 5,
        (ToolType.Axe, ToolTier.Wood) => 3,
        (ToolType.Axe, ToolTier.Stone) => 4,
        (ToolType.Axe, ToolTier.Iron) => 5,
        (ToolType.Axe, ToolTier.Gold) => 3,
        (ToolType.Axe, ToolTier.Diamond) => 6,
        (ToolType.Shovel, ToolTier.Wood) => 1,
        (ToolType.Shovel, ToolTier.Stone) => 2,
        (ToolType.Shovel, ToolTier.Iron) => 3,
        (ToolType.Shovel, ToolTier.Gold) => 1,
        (ToolType.Shovel, ToolTier.Diamond) => 4,
        _ => 1
    };

    public override bool OnUse(World world, Vector3i blockPos, Vector3i? placePos)
    {
        if (mToolType != ToolType.Hoe)
            return false;

        var b = world.GetBlock(blockPos.X, blockPos.Y, blockPos.Z);
        if (b != BlockType.Grass && b != BlockType.Dirt)
            return false;

        if (world.GetBlock(blockPos.X, blockPos.Y + 1, blockPos.Z) != BlockType.Air)
            return false;

        world.SetBlock(blockPos.X, blockPos.Y, blockPos.Z, BlockType.Farmland);
        world.SetChunkAsModified(blockPos.X, blockPos.Y, blockPos.Z);
        return true;
    }
}

public class ArmorItem : Item
{
    private readonly ItemType mType;
    private readonly string mName;
    private readonly TextureCoords mCoords;
    private readonly ArmorSlot mSlot;
    private readonly ArmorTier mTier;
    private readonly int mDurability;
    private readonly int mArmorPoints;

    public ArmorItem(ItemType type, string name, TextureCoords coords, ArmorSlot slot, ArmorTier tier,
        int durability, int armorPoints)
    {
        mType = type;
        mName = name;
        mCoords = coords;
        mSlot = slot;
        mTier = tier;
        mDurability = durability;
        mArmorPoints = armorPoints;
    }

    public override ItemType Type => mType;
    public override string Name => mName;
    public override TextureCoords ItemCoords => mCoords;
    public override int MaxStackSize => 1;
    public override ArmorSlot? ArmorSlot => mSlot;
    public override ArmorTier? ArmorTier => mTier;
    public override int MaxDurability => mDurability;
    public override int ArmorPoints => mArmorPoints;
}