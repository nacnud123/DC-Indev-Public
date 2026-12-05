using DCI.GameEntity;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Utils;

namespace DCI.Items;

public class ItemBucketEmpty : ItemBucket
{
    public override ItemType Type => ItemType.Bucket;
    public override string Name => "Bucket";
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(11, 2);
    
    private ItemType mPickedUp;

    public override bool OnUse(World world, Vector3i blockPos, Vector3i? placePos)
    {
        int x = blockPos.X, y = blockPos.Y, z = blockPos.Z;
        var block = world.GetBlock(x, y, z);

        if (block != BlockType.Water && block != BlockType.Lava)
            return false;

        if (world.GetMetadata(x, y, z) != 0)
            return false;
        
        mPickedUp = block == BlockType.Water ? ItemType.WaterBucket : ItemType.LavaBucket;
        world.SetBlock(x, y, z, BlockType.Air);
        world.SetChunkAsModified(x, y, z);
        return true;
    }

    public override ItemStack? ReplacementAfterUse(ItemStack current) => ItemStack.FromItem(mPickedUp);

    public override bool OnUseOnEntity(World world, Entity target)
    {
        if (target is not Cow cow || !cow.TryMilk())
            return false;

        mPickedUp = ItemType.MilkBucket;

        return true;
    }
}