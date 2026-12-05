using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Utils;

namespace DCI.Items;

/// <summary>Voltite wire as an item: right clicking the top of a solid block lays wire on it.</summary>
public class ItemVoltiteDust : Item
{
    public override ItemType Type => ItemType.VoltiteDust;
    public override string Name => "Voltite Dust";
    public override int MaxStackSize => 64;

    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(8, 5);

    public override bool OnUse(World world, Vector3i blockPos, Vector3i? placePos)
    {
        if (placePos is not { } at || at.Y != blockPos.Y + 1)
            return false;

        if (!BlockRegistry.IsSolid(world.GetBlock(blockPos.X, blockPos.Y, blockPos.Z)))
            return false;

        var existing = world.GetBlock(at.X, at.Y, at.Z);
        if (existing != BlockType.Air && !BlockRegistry.Get(existing).IsReplaceable)
            return false;

        // SetBlock already schedules the wire's own first tick, which joins it to any network beside it
        world.SetBlock(at.X, at.Y, at.Z, BlockType.VoltiteWire);
        world.SetChunkAsModified(at.X, at.Y, at.Z);
        return true;
    }
}
