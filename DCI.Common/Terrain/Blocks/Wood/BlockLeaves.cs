
using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

public class BlockLeaves : Block
{
    public override BlockType Type => BlockType.Leaves;
    public override string Name => "Leaves";
    public override bool KeepsMetadataAsItem => true;
    /// <summary>Metadata: bits 0 and 1 are the species, bit 3 means a log nearby was broken so check for wood</summary>
    public const byte SPECIES_MASK = 3, CHECK_DECAY = 8;
    public const int SUPPORT_RANGE = 4;

    public static byte SpeciesOf(byte metadata) => (byte)(metadata & SPECIES_MASK);

    public override string GetName(byte metadata) => $"{TreeShapeNames.Of(SpeciesOf(metadata))} Leaves";
    public override byte ItemMetadata(byte metadata) => SpeciesOf(metadata);
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Grass;
    public override bool IsFlamable => true;
    public override float Hardness => 0.2f;
    public override bool TicksRandomly => true;
    public override int LightOpacity => 1;

    public override ItemStack? GetDrop(byte metadata)
    {
        var rng = GameContext.Current.GameRandom;
        if (rng.Next(200) == 0) 
            return ItemStack.FromItem(ItemType.Apple);
        
        if (rng.Next(100) == 0) 
            return ItemStack.FromBlock(BlockType.Sapling, metadata: SpeciesOf(metadata));
        
        return null;
    }

    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(5, 2);
    public override TextureCoords BottomTextureCoords => TopTextureCoords;
    public override TextureCoords SideTextureCoords => TopTextureCoords;

    public override TextureCoords GetTopTexture(byte metadata) => (TreeShape)SpeciesOf(metadata) switch
    {
        TreeShape.Spruce => UvHelper.FromTileCoords(6, 2),
        TreeShape.Birch => UvHelper.FromTileCoords(7, 2),
        _ => TopTextureCoords,
    };

    public override TextureCoords GetSideTexture(byte metadata) => GetTopTexture(metadata);

    /// <summary>Only leaves flagged by a broken log check; with wood in range the flag clears, otherwise the leaf decays</summary>
    public override void RandomTick(World world, int x, int y, int z, Random random)
    {
        byte meta = (byte)world.GetMetadata(x, y, z);
        if ((meta & CHECK_DECAY) == 0)
            return;

        for (int bx = x - SUPPORT_RANGE; bx <= x + SUPPORT_RANGE; bx++)
        {
            for (int by = y - SUPPORT_RANGE; by <= y + SUPPORT_RANGE; by++)
            {
                for (int bz = z - SUPPORT_RANGE; bz <= z + SUPPORT_RANGE; bz++)
                {
                    if (world.GetBlock(bx, by, bz) == BlockType.Wood)
                    {
                        world.SetMetadataDirect(x, y, z, SpeciesOf(meta));
                        return;
                    }
                }
            }
        }

        var drop = GetDrop(meta);
        if (drop.HasValue)
        {
            var spawnPos = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f);
            DroppedItemEntity.SpawnEach(world, spawnPos, drop.Value, spread: 0.7f);
        }

        GameContext.Current.ParticleSystem.SpawnBlockBreakParticles(new Vector3(x, y, z), BlockType.Leaves);
        world.SetBlock(x, y, z, BlockType.Air);
        world.SetChunkAsModified(x, y, z);
    }
}