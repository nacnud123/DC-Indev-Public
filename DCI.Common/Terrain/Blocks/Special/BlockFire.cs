using DCI.Core;
using DCI.Items;
using DCI.Net;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

/// <summary>Spreading fire that burns out; metadata 0 to 15 is its age, gating spread and burnout</summary>
public class BlockFire : Block
{
    public override BlockType Type => BlockType.Fire;
    public override string Name => "Fire";

    public override RenderingType RenderType => RenderingType.Fire;

    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Fire;

    public override bool IsSolid => false;
    public override bool IsReplaceable => true;
    public override bool IsBreakable => true;
    public override float Hardness => 0f;
    public override ItemStack? GetDrop(byte metadata) => null;
    public override int LightOpacity => 0;
    public override int LightEmission => 12;
    public override int TickRate => 20;

    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(2, 9);
    public override TextureCoords BottomTextureCoords => TopTextureCoords;
    public override TextureCoords SideTextureCoords => TopTextureCoords;

    public override void OnPlaced(World world, int x, int y, int z)
    {
        bool solidBelow = BlockRegistry.IsSolid(world.GetBlock(x, y - 1, z));
        if (!solidBelow && !CanNeighborCatchFire(world, x, y, z))
        {
            world.SetBlock(x, y, z, BlockType.Air);
            world.SetChunkAsModified(x, y, z);
            return;
        }

        if (world.GetBlock(x, y - 1, z) == BlockType.Obsidian && !world.ServerDrivenBlockTicks &&
            BlockNetherPortal.TryCreatePortal(world, x, y, z))
        {
            GameContext.Current?.PlayEffect(EffectId.PortalCreate, new Vector3i(x, y, z), 0);
            return;
        }

        world.ScheduleBlockTick(x, y, z);
    }

    public override void ScheduledTick(World world, int x, int y, int z, Random random)
    {
        int age = world.GetMetadata(x, y, z);
        if (age < 15)
        {
            age++;
            world.SetMetadata(x, y, z, (byte)age);
        }

        bool hasFlammableNeighbor = CanNeighborCatchFire(world, x, y, z);
        bool solidBelow = BlockRegistry.IsSolid(world.GetBlock(x, y - 1, z));

        bool eternal = world.GetBlock(x, y - 1, z) == BlockType.Emberstone;

        if (!hasFlammableNeighbor)
        {
            if (!eternal && (!solidBelow || age > 3))
            {
                world.SetBlock(x, y, z, BlockType.Air);
                world.SetChunkAsModified(x, y, z);
                return;
            }
        }
        else
        {
            bool flammableBelow = GetEncouragement(world.GetBlock(x, y - 1, z)) > 0;
            if (!eternal && !flammableBelow && age == 15 && random.Next(4) == 0)
            {
                world.SetBlock(x, y, z, BlockType.Air);
                world.SetChunkAsModified(x, y, z);
                return;
            }
        }

        if (age % 5 == 0 && age > 5)
        {
            TryIgniteNeighbor(world, x - 1, y, z, 300, random);
            TryIgniteNeighbor(world, x + 1, y, z, 300, random);
            TryIgniteNeighbor(world, x, y - 1, z, 100, random);
            TryIgniteNeighbor(world, x, y + 1, z, 200, random);
            TryIgniteNeighbor(world, x, y, z - 1, 300, random);
            TryIgniteNeighbor(world, x, y, z + 1, 300, random);

            for (int nx = x - 1; nx <= x + 1; nx++)
            {
                for (int ny = y - 1; ny <= y + 4; ny++)
                {
                    for (int nz = z - 1; nz <= z + 1; nz++)
                    {
                        if (nx == x && ny == y && nz == z) continue;
                        if (world.GetBlock(nx, ny, nz) != BlockType.Air) continue;

                        int encouragement = GetMaxEncouragement(world, nx, ny, nz);
                        if (encouragement <= 0) continue;

                        int baseChance = ny > y + 1 ? 100 + (ny - (y + 1)) * 100 : 100;
                        if (random.Next(baseChance) < encouragement)
                        {
                            world.SetBlock(nx, ny, nz, BlockType.Fire);
                            world.SetChunkAsModified(x, y, z);
                        }
                    }
                }
            }
        }

        // Does nothing if this fire was replaced while spreading
        world.ScheduleBlockTick(x, y, z);
    }

    public override void RandomDisplayTick(World world, int x, int y, int z, Random random)
    {
        GameContext.Current?.ParticleSystem?.SpawnSmokeParticle(new Vector3(x, y, z));

        if (random.Next(24) == 0)
        {
            GameContext.Current?.PlayEffect(EffectId.FireCrackle, new Vector3i(x, y, z), 0);
        }
    }

    /// <summary>Flammability: encouragement is the fuel given to nearby fire, catchability how easily it ignites; 0 means it won't burn</summary>
    public static int GetEncouragement(BlockType type) => type switch
    {
        BlockType.Planks => 5,
        BlockType.Wood => 5,
        BlockType.WoodSlab => 5,
        BlockType.DoubleWoodSlab => 5,
        BlockType.WoodenStair => 5,
        BlockType.Leaves => 30,
        BlockType.Bookcase => 30,
        BlockType.TNT => 15,
        BlockType.Wool => 30,
        BlockType.YellowFlower => 30,
        BlockType.RedFlower => 30,
        BlockType.BrownMushroom => 30,
        BlockType.RedMushroom => 30,
        BlockType.GrassTuft => 30,
        BlockType.Sapling => 30,
        BlockType.DuncanBlock => 5,
        _ => 0
    };

    public static int GetCatchability(BlockType type) => type switch
    {
        BlockType.Planks => 20,
        BlockType.Wood => 5,
        BlockType.WoodSlab => 20,
        BlockType.DoubleWoodSlab => 20,
        BlockType.WoodenStair => 20,
        BlockType.Leaves => 60,
        BlockType.Bookcase => 20,
        BlockType.TNT => 100,
        BlockType.Wool => 60,
        BlockType.YellowFlower => 60,
        BlockType.RedFlower => 60,
        BlockType.BrownMushroom => 60,
        BlockType.RedMushroom => 60,
        BlockType.GrassTuft => 60,
        BlockType.Sapling => 60,
        BlockType.DuncanBlock => 20,
        _ => 0
    };

    public static bool CanNeighborCatchFire(World world, int x, int y, int z) =>
        GetEncouragement(world.GetBlock(x - 1, y, z)) > 0 ||
        GetEncouragement(world.GetBlock(x + 1, y, z)) > 0 ||
        GetEncouragement(world.GetBlock(x, y - 1, z)) > 0 ||
        GetEncouragement(world.GetBlock(x, y + 1, z)) > 0 ||
        GetEncouragement(world.GetBlock(x, y, z - 1)) > 0 ||
        GetEncouragement(world.GetBlock(x, y, z + 1)) > 0;

    private static int GetMaxEncouragement(World world, int x, int y, int z)
    {
        int max = 0;
        max = Math.Max(max, GetEncouragement(world.GetBlock(x - 1, y, z)));
        max = Math.Max(max, GetEncouragement(world.GetBlock(x + 1, y, z)));
        max = Math.Max(max, GetEncouragement(world.GetBlock(x, y - 1, z)));
        max = Math.Max(max, GetEncouragement(world.GetBlock(x, y + 1, z)));
        max = Math.Max(max, GetEncouragement(world.GetBlock(x, y, z - 1)));
        max = Math.Max(max, GetEncouragement(world.GetBlock(x, y, z + 1)));
        return max;
    }

    /// <summary>Chance is the roll's denominator, so lower is more likely</summary>
    private static void TryIgniteNeighbor(World world, int x, int y, int z, int chance, Random random)
    {
        var blockType = world.GetBlock(x, y, z);
        int catchability = GetCatchability(blockType);
        if (catchability <= 0) return;

        if (random.Next(chance) >= catchability) return;

        if (blockType == BlockType.TNT)
        {
            BlockTNT.Ignite(world, x, y, z);
        }
        else if (random.Next(2) == 0)
        {
            world.SetBlock(x, y, z, BlockType.Fire);
            world.SetChunkAsModified(x, y, z);
        }
        else
        {
            world.SetBlock(x, y, z, BlockType.Air);
            world.SetChunkAsModified(x, y, z);
        }
    }
}