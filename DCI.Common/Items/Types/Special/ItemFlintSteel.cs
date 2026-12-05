
using DCI.Core;
using DCI.Net;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Utils;

namespace DCI.Items;

/// <summary>Lights TNT it's used on, otherwise fire in the adjacent air block; fixed durability like the bow.</summary>
public class ItemFlintSteel : Item
{
    public override ItemType Type => ItemType.FlintSteel;
    public override string Name => "Flint & Steel";
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(11, 1);
    public override ToolType ToolType => ToolType.Misc;
    public override int MaxDurability => 64;
    public override int MaxStackSize => 1;

    public override bool OnUse(World world, Vector3i blockPos, Vector3i? placePos)
    {
        // No placePos means nothing was clicked, and blockPos is then just zero
        if (placePos.HasValue && world.GetBlock(blockPos.X, blockPos.Y, blockPos.Z) == BlockType.TNT)
        {
            BlockTNT.Ignite(world, blockPos.X, blockPos.Y, blockPos.Z);
            GameContext.Current?.PlayEffect(EffectId.Ignite, blockPos, 0);
            return true;
        }

        if (!placePos.HasValue)
            return false;

        int fx = placePos.Value.X, fy = placePos.Value.Y, fz = placePos.Value.Z;
        if (world.GetBlock(fx, fy, fz) != BlockType.Air)
            return false;

        world.SetBlock(fx, fy, fz, BlockType.Fire);
        world.SetChunkAsModified(fx, fy, fz);

        GameContext.Current?.PlayEffect(EffectId.Ignite, placePos.Value, 0);
        return true;
    }
}
