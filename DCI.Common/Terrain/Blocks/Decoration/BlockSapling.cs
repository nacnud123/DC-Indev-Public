using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

/// <summary>Sapling: a non solid cross sprite with a chance to grow into a tree on a random tick</summary>
public class BlockSapling : Block
{
    public override BlockType Type => BlockType.Sapling;
    public override string Name => "Sapling";
    public override string GetName(byte metadata) => $"{TreeShapeNames.Of(metadata)} Sapling";
    public override bool KeepsMetadataAsItem => true;
    public override RenderingType RenderType => RenderingType.Cross;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Dirt;
    public override bool IsFlamable => true;
    public override bool IsSolid => false;
    public override int LightOpacity => 0;
    public override float Hardness => 0.0f;
    public override bool TicksRandomly => true;
    public override bool SuffocatesBeneath => true;
    public override bool NeedsSupportBelow => true;
    public override List<BlockType> BlocksThatCanSupport => new List<BlockType>() { BlockType.Grass, BlockType.Dirt };

    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(8, 2);
    public override TextureCoords BottomTextureCoords => TopTextureCoords;
    public override TextureCoords SideTextureCoords => TopTextureCoords;

    public override TextureCoords GetTopTexture(byte metadata) => (TreeShape)metadata switch
    {
        TreeShape.Spruce => UvHelper.FromTileCoords(9, 2),
        TreeShape.Birch => UvHelper.FromTileCoords(10, 2),
        _ => TopTextureCoords,
    };

    public override TextureCoords GetSideTexture(byte metadata) => GetTopTexture(metadata);
    public override TextureCoords GetIconTexture(byte metadata) => GetTopTexture(metadata);

    public override void RandomTick(World world, int x, int y, int z, Random random)
    {
        if (world.GetBlock(x, y + 1, z) != BlockType.Air)
            return;

        if (random.Next(5) != 0)
            return;

        world.GrowTree(x, y, z, (TreeShape)world.GetMetadata(x, y, z), random);
    }
}