using DCI.Rendering;
using DCI.Terrain;
using DCI.Utils;

namespace DCI.Items;

public class ItemBucketLava: ItemBucket
{
    public override ItemType Type => ItemType.LavaBucket;
    public override string Name => "Lava Bucket";
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(13, 2);

    public override bool OnUse(World world, Vector3i blockPos, Vector3i? placePos)
    {
        if (!placePos.HasValue)
            return false;

        int x = placePos.Value.X, y = placePos.Value.Y, z = placePos.Value.Z;

        if (world.GetBlock(x, y, z) != BlockType.Air)
            return false;
        
        world.SetBlock(x, y, z, BlockType.Lava);
        world.SetMetadata(x, y, z, 0);
        world.SetChunkAsModified(x, y, z);
        
        return true;
    }
    
    public override ItemStack? ReplacementAfterUse(ItemStack current) => ItemStack.FromItem(ItemType.Bucket);
}