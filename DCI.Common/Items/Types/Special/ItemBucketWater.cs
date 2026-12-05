using DCI.Core;
using DCI.Net;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Utils;

namespace DCI.Items;

public class ItemBucketWater: ItemBucket
{
    public override ItemType Type => ItemType.WaterBucket;
    public override string Name => "Water Bucket";
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(12, 2);

    public override bool OnUse(World world, Vector3i blockPos, Vector3i? placePos)
    {
        if (!placePos.HasValue)
            return false;

        int x = placePos.Value.X, y = placePos.Value.Y, z = placePos.Value.Z;

        if (world.GetBlock(x, y, z) != BlockType.Air)
            return false;

        if (world.IsNether)
        {
            if (!world.ServerDrivenBlockTicks)
            {
                GameContext.Current.PlayEffect(EffectId.Evaporate, placePos.Value, 0);
            }
            return true;
        }

        world.SetBlock(x, y, z, BlockType.Water);
        world.SetMetadata(x, y, z, 0);
        world.SetChunkAsModified(x, y, z);
        return true;
    }

    public override ItemStack? ReplacementAfterUse(ItemStack current) => ItemStack.FromItem(ItemType.Bucket);
}