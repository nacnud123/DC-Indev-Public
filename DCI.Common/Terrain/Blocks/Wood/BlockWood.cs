using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

public class BlockWood : Block
{
    public override BlockType Type => BlockType.Wood;
    public override string Name => "Wood";
    public override bool KeepsMetadataAsItem => true;
    public override string GetName(byte metadata) => $"{TreeShapeNames.Of(metadata)} Wood";

    public override float Hardness => 2.0f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Wooden;
    public override ToolType PreferredTool => ToolType.Axe;
    public override bool IsFlamable => true;

    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(1, 2);
    public override TextureCoords BottomTextureCoords => TopTextureCoords;
    public override TextureCoords SideTextureCoords => UvHelper.FromTileCoords(0, 2);

    public override TextureCoords GetSideTexture(byte metadata) => (TreeShape)metadata switch
    {
        TreeShape.Spruce => UvHelper.FromTileCoords(2, 2),
        TreeShape.Birch => UvHelper.FromTileCoords(3, 2),
        _ => SideTextureCoords,
    };

    public override void OnRemoved(World world, int x, int y, int z, byte oldMetadata)
    {
        const int R = BlockLeaves.SUPPORT_RANGE;
        for (int dx = -R; dx <= R; dx++)
        {
            for (int dy = -R; dy <= R; dy++)
            {
                for (int dz = -R; dz <= R; dz++)
                {
                    int lx = x + dx, ly = y + dy, lz = z + dz;
                    if (world.GetBlock(lx, ly, lz) != BlockType.Leaves)
                        continue;

                    byte m = (byte)world.GetMetadata(lx, ly, lz);
                    if ((m & BlockLeaves.CHECK_DECAY) == 0)
                    {
                        world.SetMetadataDirect(lx, ly, lz, (byte)(m | BlockLeaves.CHECK_DECAY));
                    }
                }
            }
        }
    }
}