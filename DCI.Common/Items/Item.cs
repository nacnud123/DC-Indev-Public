using DCI.GameEntity;
using DCI.Rendering;
using DCI.Terrain;

namespace DCI.Items;

/// <summary>Base for every non block item; one subclass per ItemType, held by ItemRegistry.</summary>
public abstract class Item
{
    public abstract ItemType Type { get; }

    public abstract string Name { get; }

    public abstract TextureCoords ItemCoords { get; }

    public virtual ToolType ToolType => ToolType.None;

    public virtual ToolTier ToolTier => ToolTier.None;

    public virtual int MaxDurability => -1;

    public virtual float MiningSpeed => 1f;

    public virtual int AttackDamage => 1;

    public virtual bool IsFood => false;

    public virtual int FoodRestore => 0;

    public virtual int MaxStackSize => 1;

    public virtual bool SkipBlockRaycast => false;

    public virtual ArmorSlot? ArmorSlot => null;

    public virtual ArmorTier? ArmorTier => null;

    public virtual int ArmorPoints => 0;

    public bool IsTool => ToolType != ToolType.None;

    public bool IsArmor => ArmorSlot.HasValue;

    public virtual bool OnUse(World world, Vector3i blockPos, Vector3i? placePos) => false;

    public virtual Vector3 IconTint => Vector3.One;

    public virtual ItemStack? ReplacementAfterUse(ItemStack current) => null;

    public virtual bool OnUseOnEntity(World world, Entity target) => false;
    
    public virtual ItemStack? CraftingRemainder(ItemStack consumed) => null;
}
