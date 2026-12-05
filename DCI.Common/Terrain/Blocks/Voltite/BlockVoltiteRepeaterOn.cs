using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Voltite;

public class BlockVoltiteRepeaterOn: BlockVoltiteRepeater
{
    public override BlockType Type => BlockType.VoltiteRepeaterOn;
    public override string Name => "Voltite Repeater";
    protected override bool IsOn => true;
    public override bool ShowInInventory => false;
    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(4, 8);
    public override TextureCoords SideTextureCoords => BlockRegistry.GetSideTexture(BlockType.Stone);
}