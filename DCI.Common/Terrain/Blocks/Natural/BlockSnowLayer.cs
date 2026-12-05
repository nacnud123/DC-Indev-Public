using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

public class BlockSnowLayer : Block
{
    public override BlockType Type => BlockType.SnowLayer;
    public override string Name => "Snow Layer";
    public override RenderingType RenderType => RenderingType.Slab;
    public override bool IsSolid => false;
    public override bool NeedsSupportBelow => true;
    public override bool TicksRandomly => true;
    public override int LightOpacity => 0;
    public override bool SuffocatesBeneath => true;
    public override float Hardness => 0.1f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Sand;
    public override ToolType PreferredTool => ToolType.Shovel;

    public override TextureCoords SideTextureCoords => UvHelper.FromTileCoords(9, 0);
    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(9, 0);

    public override ItemStack? GetDrop(byte metadata) => null;
    public override ItemStack? GetDrop(byte metadata, Item? tool) =>
        tool?.ToolType == ToolType.Shovel ? ItemStack.FromItem(ItemType.Snowball) : null;

    public override Vector3 BoundsMax => new(1f, 2f / 16f, 1f);

    public override void RandomTick(World world, int x, int y, int z, Random rng)
    {
        if (world.GetBlockLight(x, y, z) <= 11 - LightOpacity)
            return;

        world.SetBlock(x, y, z, BlockType.Air);
    }
}