using DCI.Net;
using DCI.Core;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

/// <summary>Shares BlockFluid's flow simulation with water</summary>
public class BlockLava : BlockFluid
{
    public override BlockType Type => BlockType.Lava;
    public override string Name => "Lava";

    public override int LightEmission => 15;

    /// <summary>Doesn't change lava's own rendering (isLava in fragment.glsl hardcodes that); tints blocks lava lights up nearby instead.</summary>
    public override Vector3 LightEmissionColor => new(1.0f, 0.6f, 0.3f);
    public override int LightOpacity => 3;
    public override bool ShowInInventory => true;

    public override int TickRate => 25;

    protected override int DecayPerBlock => 2;

    protected override int DecayPerBlockIn(World world) =>
        world.IsNether ? 1 : DecayPerBlock;
    protected override BlockType OpposingFluid => BlockType.Water;

    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(1, 9);
    public override TextureCoords BottomTextureCoords => TopTextureCoords;
    public override TextureCoords SideTextureCoords => TopTextureCoords;

    public override bool TicksRandomly => true;

    protected override void OnMeetOpposingFluid(World world, int x, int y, int z)
    {
        world.SetBlock(x, y, z, BlockType.Stone);
        world.SetMetadata(x, y, z, 0);

        // An effect, not PlayAudio: it fades with distance, and a server sends it to nearby players
        GameContext.Current?.PlayEffect(EffectId.Extinguish, new Vector3i(x, y, z), 0);
    }

    public override void RandomTick(World world, int x, int y, int z, Random random)
    {
        if (world.GetMetadata(x, y, z) != 0)
            return;

        int hops = random.Next(3);
        for (int i = 0; i < hops; i++)
        {
            x += random.Next(3) - 1;
            y++;
            z += random.Next(3) - 1;

            var block = world.GetBlock(x, y, z);
            if (block == BlockType.Air)
            {
                if (Flammable(world, x - 1, y, z) || Flammable(world, x + 1, y, z) || Flammable(world, x, y, z - 1)
                    || Flammable(world, x, y, z + 1) || Flammable(world, x, y - 1, z) || Flammable(world, x, y + 1, z))
                {
                    world.SetBlock(x, y, z, BlockType.Fire);
                    return;
                }
            }
        }
    }

    public override void RandomDisplayTick(World world, int x, int y, int z, Random random)
    {
        if (world.GetBlock(x, y + 1, z) != BlockType.Air)
            return;

        if (random.Next(100) == 0)
        {
            GameContext.Current?.ParticleSystem?.SpawnLavaSpark(new Vector3(x, y, z));
        }

        if (random.Next(1000) == 0)
        {
            GameContext.Current?.PlayEffect(EffectId.LavaBubble, new Vector3i(x, y, z), 0);
        }
    }

    private static bool Flammable(World world, int x, int y, int z) =>
        BlockRegistry.Get(world.GetBlock(x, y, z)).IsFlamable;
}