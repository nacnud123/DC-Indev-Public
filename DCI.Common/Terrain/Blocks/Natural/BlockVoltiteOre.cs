using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

/// <summary>Voltite ore: touching it swaps to the lit type, same tile, with light 9 and dust.</summary>
public class BlockVoltiteOre : Block
{
    private readonly bool mIsLit;

    public BlockVoltiteOre(bool lit) => mIsLit = lit;

    public override BlockType Type => mIsLit ? BlockType.VoltiteOreLit : BlockType.VoltiteOre;
    public override string Name => "Voltite Ore";
    public override float Hardness => 2.0f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Stone;
    public override ToolType PreferredTool => ToolType.Pickaxe;
    public override ToolTier MinimumTier => ToolTier.Iron;
    public override bool ShowInInventory => !mIsLit;

    public override int LightEmission => mIsLit ? 9 : 0;

    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(5, 1);
    public override TextureCoords SideTextureCoords => TopTextureCoords;
    public override TextureCoords BottomTextureCoords => TopTextureCoords;

    private const int FADE_CHANCE = 20;
    public override int TickRate => mIsLit ? 20 : 0;
    public override bool TicksRandomly => mIsLit;

    public override ItemStack? GetDrop(byte metadata) =>
        ItemStack.FromItem(ItemType.VoltiteDust, GameContext.Current.GameRandom.Next(4, 6));

    public override void OnPunched(World world, int x, int y, int z) => Glow(world, x, y, z);

    public override void OnEntityWalking(World world, int x, int y, int z, Random random) => Glow(world, x, y, z);

    public override bool OnRightClick(World world, int x, int y, int z)
    {
        Glow(world, x, y, z);
        return false;
    }

    public override void ScheduledTick(World world, int x, int y, int z, Random random)
    {
        if (random.Next(FADE_CHANCE) == 0)
        {
            Fade(world, x, y, z);
        }
        else
        {
            world.ScheduleBlockTick(x, y, z);
        }
    }

    public override void RandomTick(World world, int x, int y, int z, Random random) => Fade(world, x, y, z);

    public override void RandomDisplayTick(World world, int x, int y, int z, Random random)
    {
        if (mIsLit)
        {
            SpawnDust(world, x, y, z, random);
        }
    }

    private static void Glow(World world, int x, int y, int z)
    {
        SpawnDust(world, x, y, z, GameContext.Current.GameRandom);

        // A connected client only shows the dust; the server lights the ore and sends the change
        if (world.ServerDrivenBlockTicks)
            return;

        if (world.GetBlock(x, y, z) != BlockType.VoltiteOre)
            return;

        world.SetBlock(x, y, z, BlockType.VoltiteOreLit);
        world.SetChunkAsModified(x, y, z);

        // SetBlock only schedules the neighbours, not the block itself
        world.ScheduleBlockTick(x, y, z);
    }

    private void Fade(World world, int x, int y, int z)
    {
        if (!mIsLit || world.GetBlock(x, y, z) != BlockType.VoltiteOreLit)
            return;

        world.SetBlock(x, y, z, BlockType.VoltiteOre);
        world.SetChunkAsModified(x, y, z);
    }

    private static void SpawnDust(World world, int x, int y, int z, Random random)
    {
        var particles = GameContext.Current.ParticleSystem;
        const float OFF = 1f / 16f;

        for (int face = 0; face < 6; face++)
        {
            float px = x + random.NextSingle();
            float py = y + random.NextSingle();
            float pz = z + random.NextSingle();

            switch (face)
            {
                case 0 when !IsOpaque(world, x, y + 1, z): py = y + 1 + OFF; break;
                case 1 when !IsOpaque(world, x, y - 1, z): py = y - OFF; break;
                case 2 when !IsOpaque(world, x, y, z + 1): pz = z + 1 + OFF; break;
                case 3 when !IsOpaque(world, x, y, z - 1): pz = z - OFF; break;
                case 4 when !IsOpaque(world, x + 1, y, z): px = x + 1 + OFF; break;
                case 5 when !IsOpaque(world, x - 1, y, z): px = x - OFF; break;
                default: continue;
            }

            particles.SpawnVoltiteDustParticle(new Vector3(px, py, pz));
        }
    }

    private static bool IsOpaque(World world, int x, int y, int z)
    {
        var type = world.GetBlock(x, y, z);
        return BlockRegistry.IsSolid(type) && !BlockRegistry.IsTransparent(type);
    }
}
