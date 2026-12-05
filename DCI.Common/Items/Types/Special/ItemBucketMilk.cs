using DCI.Rendering;
using DCI.Utils;

namespace DCI.Items;

public class ItemBucketMilk : ItemBucket
{
    public override ItemType Type => ItemType.MilkBucket;
    public override string Name => "Milk Bucket";
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(14, 2);

    public override bool IsFood => true;
    public override int FoodRestore => 20;

    public override ItemStack? ReplacementAfterUse(ItemStack current) => ItemStack.FromItem(ItemType.Bucket);
    
    public override ItemStack? CraftingRemainder(ItemStack consumed) => ItemStack.FromItem(ItemType.Bucket);
}
