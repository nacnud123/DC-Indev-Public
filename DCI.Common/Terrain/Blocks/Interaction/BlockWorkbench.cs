using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Interaction;

/// <summary>A plain cube with fixed sides: front and back show one side tile, left and right the other</summary>
public class BlockWorkbench : SimpleBlock
{
    private static readonly TextureCoords OtherSide = UvHelper.FromTileCoords(2, 5);

    public BlockWorkbench() : base(BlockType.WorkBench, "Workbench",
        top: UvHelper.FromTileCoords(0, 5), bottom: UvHelper.FromTileCoords(4, 2), side: UvHelper.FromTileCoords(1, 5),
        hardness: 2.5f, breakMaterial: BlockBreakMaterial.Wooden, preferredTool: ToolType.Axe, isFlamable: true)
    {
    }

    public override TextureCoords LeftTextureCoords => OtherSide;
    public override TextureCoords RightTextureCoords => OtherSide;
}
