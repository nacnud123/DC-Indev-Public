using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

/// <summary>Absorbs nearby fluid blocks within ABSORB_RADIUS when placed or on a random tick, turning them to air.</summary>
public class BlockSponge : Block
{
    public const int ABSORB_RADIUS = 3;

    public override BlockType Type => BlockType.Sponge;
    public override string Name => "Sponge";
    public override float Hardness => 0.5f;
    public override bool TicksRandomly => true;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Dirt;

    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(3, 4);
    public override TextureCoords BottomTextureCoords => TopTextureCoords;
    public override TextureCoords SideTextureCoords => TopTextureCoords;

    public override void OnPlaced(World world, int x, int y, int z) => AbsorbFluids(world, x, y, z);
    public override void RandomTick(World world, int x, int y, int z, Random random) => AbsorbFluids(world, x, y, z);

    public override void OnRemoved(World world, int x, int y, int z)
    {
        for (int dx = -(ABSORB_RADIUS + 1); dx <= (ABSORB_RADIUS + 1); dx++)
        {
            for (int dy = -(ABSORB_RADIUS + 1); dy <= (ABSORB_RADIUS + 1); dy++)
            {
                for (int dz = -(ABSORB_RADIUS + 1); dz <= (ABSORB_RADIUS + 1); dz++)
                {
                    if (BlockRegistry.IsFluid(world.GetBlock(x + dx, y + dy, z + dz)))
                    {
                        world.ScheduleBlockTick(x + dx, y + dy, z + dz);
                    }
                }
            }
        }
    }

    private static void AbsorbFluids(World world, int x, int y, int z)
    {
        for (int dx = -ABSORB_RADIUS; dx <= ABSORB_RADIUS; dx++)
        {
            for (int dy = -ABSORB_RADIUS; dy <= ABSORB_RADIUS; dy++)
            {
                for (int dz = -ABSORB_RADIUS; dz <= ABSORB_RADIUS; dz++)
                {
                    if (BlockRegistry.IsFluid(world.GetBlock(x + dx, y + dy, z + dz)))
                    {
                        world.SetBlock(x + dx, y + dy, z + dz, BlockType.Air);
                        world.SetChunkAsModified(x, y, z);
                    }
                }
            }
        }
    }
}