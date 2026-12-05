using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

public class BlockSugarCane : Block
{
    public override BlockType Type => BlockType.SugarCane;
    public override string Name => "Sugar Cane";
    public override float Hardness => 0f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Grass;
    public override RenderingType RenderType => RenderingType.Cross;
    public override bool IsSolid => false;
    public override bool HasCrossOffset => false;
    public override int LightOpacity => 0;
    public override bool NeedsSupportBelow => true;
    public override bool TicksRandomly => true;
    public override bool ShowInInventory => false;
    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromItem(ItemType.SugarCaneItem);
    public override TextureCoords SideTextureCoords => UvHelper.FromTileCoords(7, 3);

    public override void RandomTick(World world, int x, int y, int z, Random random)
    {
        if (!CanStayAt(world, x, y, z))
        {
            world.SetBlock(x, y, z, BlockType.Air);
            return;
        }

        int height = 1;
        while (world.GetBlock(x, y - height, z) == BlockType.SugarCane)
        {
            height++;
        }

        if (height < 3 && world.GetBlock(x, y + 1, z) == BlockType.Air && random.Next(16) == 0)
        {
            world.SetBlock(x, y + 1, z, BlockType.SugarCane);
            world.SetChunkAsModified(x, y + 1, z);
        }
    }

    public static bool CanStayAt(World world, int x, int y, int z)
    {
        var below = world.GetBlock(x, y - 1, z);
        if (below == BlockType.SugarCane)
            return true;

        return below is BlockType.Sand or BlockType.Dirt or BlockType.Grass && HasWaterAdjacentToBase(world, x, y - 1, z);
    }

    private static bool HasWaterAdjacentToBase(World world, int x, int y, int z) =>
        world.GetBlock(x - 1, y, z) == BlockType.Water || world.GetBlock(x + 1, y, z) == BlockType.Water ||
        world.GetBlock(x, y, z - 1) == BlockType.Water || world.GetBlock(x, y, z + 1) == BlockType.Water;
}