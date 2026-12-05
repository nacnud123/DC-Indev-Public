using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Utils;

namespace DCI.Items;

public class ItemSugarCaneItem : Item
{
    public override ItemType Type => ItemType.SugarCaneItem;
    public override string Name => "Sugar Cane";
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(2, 6);
    public override int MaxStackSize => 64;

    public override bool OnUse(World world, Vector3i blockPos, Vector3i? placePos)
    {
        var clicked = world.GetBlock(blockPos.X, blockPos.Y, blockPos.Z);
        var target = clicked is BlockType.SnowLayer or BlockType.GrassTuft ? blockPos : placePos;
        if (target is not { } p)
            return false;

        var existing = world.GetBlock(p.X, p.Y, p.Z);
        if (existing != BlockType.Air && !BlockRegistry.Get(existing).IsReplaceable)
            return false;

        if (!BlockSugarCane.CanStayAt(world, p.X, p.Y, p.Z))
            return false;

        world.SetBlock(p.X, p.Y, p.Z, BlockType.SugarCane);
        world.SetChunkAsModified(p.X, p.Y, p.Z);
        return true;
    }
}
