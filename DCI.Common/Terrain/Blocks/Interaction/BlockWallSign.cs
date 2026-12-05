using DCI.BlockEntities;
using DCI.Core;
using DCI.Items;

namespace DCI.Terrain.Blocks.Interaction;

/// <summary>A sign on a wall, placed when a sign is used on a side face; shares SignData and editing with BlockSign.</summary>
public class BlockWallSign : Block
{
    public override (Vector3 Min, Vector3 Max) GetBounds(World world, int x, int y, int z) =>
        Box(GetLocalBounds(Facing(world.GetMetadata(x, y, z))));

    public override BlockType Type => BlockType.WallSign;
    public override int MaxStackSize => 1;
    public override string Name => "Wall Sign";
    public override RenderingType RenderType => RenderingType.Flat;
    public override bool IsSolid => false;
    public override float Hardness => 1f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Wooden;
    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(BlockType.Sign);

    public override bool ShowInInventory => false;

    public override int LightOpacity => 0;

    /// <summary>1 north, 2 south, 3 east, 4 west, like ladders and torches</summary>
    public static int Facing(int meta) => meta & 7;

    public static (float x0, float y0, float z0, float x1, float y1, float z1) GetLocalBounds(int facing)
    {
        const float THICK = 1f / 16f;
        const float Y0 = 0.3f, Y1 = 0.7f;
        return facing switch
        {
            1 => (0f, Y0, 0f, 1f, Y1, THICK),
            2 => (0f, Y0, 1f - THICK, 1f, Y1, 1f),
            3 => (1f - THICK, Y0, 0f, 1f, Y1, 1f),
            _ => (0f, Y0, 0f, THICK, Y1, 1f),
        };
    }

    public override void OnPlaced(World world, int x, int y, int z) =>
        BlockEntityManager.GetOrCreateSign(new Vector3i(x, y, z));

    public override bool OnRightClick(World world, int x, int y, int z)
    {
        var pos = new Vector3i(x, y, z);
        BlockEntityManager.GetOrCreateSign(pos);
        GameContext.Current.OpenSignEdit(pos);

        return true;
    }
}
