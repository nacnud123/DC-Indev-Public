using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

public class BlockDeadBush: Block
{
    public override BlockType Type => BlockType.DeadBush;
    public override string Name => "Dead Bush";
    public override RenderingType RenderType => RenderingType.Cross;
    public override bool IsSolid => false;
    public override bool IsReplaceable => true;
    public override bool NeedsSupportBelow => true;
    public override int LightOpacity => 0;
    public override float Hardness => 0f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Grass;
    public override List<BlockType> BlocksThatCanSupport => [BlockType.Sand];
    public override ItemStack? GetDrop(byte metadata) => null;
    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(13, 2);
    public override TextureCoords SideTextureCoords => TopTextureCoords;
}