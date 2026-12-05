using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Voltite;

public class BlockVoltiteRepeaterOff: BlockVoltiteRepeater
{
    public override BlockType Type => BlockType.VoltiteRepeaterOff;
    public override string Name => "Voltite Repeater";
    protected override bool IsOn => false;
    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(5, 8);
    public override TextureCoords SideTextureCoords => BlockRegistry.GetSideTexture(BlockType.Stone);
}