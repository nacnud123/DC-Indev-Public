using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Utils;

namespace DCI.Items;

public class ItemCake : Item
{
    public override ItemType Type => ItemType.CakeItem;
    public override string Name => "Cake";
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(15, 6);
    public override int MaxStackSize => 1;

    public override bool OnUse(World world, Vector3i blockPos, Vector3i? placePos)
    {
        if (placePos is not { } at || at.Y != blockPos.Y + 1)
            return false;

        if (!BlockRegistry.IsSolid(world.GetBlock(blockPos.X, blockPos.Y, blockPos.Z)))
            return false;

        if (world.GetBlock(at.X, at.Y, at.Z) != BlockType.Air)
            return false;
        
        world.SetBlock(at.X, at.Y, at.Z, BlockType.Cake);
        world.SetChunkAsModified(at.X, at.Y, at.Z);
        return true;
    }
}