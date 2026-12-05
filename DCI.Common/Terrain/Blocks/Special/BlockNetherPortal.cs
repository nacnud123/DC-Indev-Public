using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

/// <summary>A thin swirling sheet in an obsidian frame, gone when the frame breaks</summary>
public class BlockNetherPortal : Block
{
    public override MeshShape MeshShape => MeshShape.Portal;

    public override (Vector3 Min, Vector3 Max) GetBounds(World world, int x, int y, int z) => GetLocalBounds(world, x, y, z);

    public const int TILE_X = 4, TILE_Y = 9;

    public override BlockType Type => BlockType.NetherPortal;
    public override string Name => "Underburn Portal";
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Glass;

    public override bool IsSolid => false;
    public override bool IsBreakable => false;
    public override bool ShowInInventory => false;
    public override int LightEmission => 11;
    public override Vector3 LightEmissionColor => new(1.0f, 0.3f, 0.2f);
    public override int LightOpacity => 0;
    public override int TickRate => 1;
    public override ItemStack? GetDrop(byte metadata) => null;

    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(TILE_X, TILE_Y);
    public override TextureCoords BottomTextureCoords => TopTextureCoords;
    public override TextureCoords SideTextureCoords => TopTextureCoords;

    /// <summary>Fills the 2 by 3 frame around a bottom inside cell with portal. The four corners may be missing.</summary>
    public static bool TryCreatePortal(World world, int x, int y, int z)
    {
        int dx = IsObsidian(world, x - 1, y, z) || IsObsidian(world, x + 1, y, z) ? 1 : 0;
        int dz = IsObsidian(world, x, y, z - 1) || IsObsidian(world, x, y, z + 1) ? 1 : 0;
        if (dx == dz)
            return false;

        // Lit in the second column, so start from the first
        if (world.GetBlock(x - dx, y, z - dz) == BlockType.Air)
        {
            x -= dx;
            z -= dz;
        }

        for (int w = -1; w <= 2; w++)
        {
            for (int h = -1; h <= 3; h++)
            {
                bool side = w == -1 || w == 2, end = h == -1 || h == 3;
                if (side && end)
                    continue;

                var block = world.GetBlock(x + dx * w, y + h, z + dz * w);
                if (side || end ? block != BlockType.Obsidian : block is not (BlockType.Air or BlockType.Fire))
                    return false;
            }
        }

        for (int w = 0; w < 2; w++)
        {
            for (int h = 0; h < 3; h++)
            {
                world.SetBlock(x + dx * w, y + h, z + dz * w, BlockType.NetherPortal);
                world.SetChunkAsModified(x + dx * w, y + h, z + dz * w);
            }
        }

        return true;
    }

    public override void ScheduledTick(World world, int x, int y, int z, Random random)
    {
        if (InWholeFrame(world, x, y, z))
            return;

        world.SetBlock(x, y, z, BlockType.Air);
        world.SetChunkAsModified(x, y, z);
    }

    private static bool InWholeFrame(World world, int x, int y, int z)
    {
        bool alongX = RunsAlongX(world, x, y, z);
        bool alongZ = IsPortal(world, x, y, z - 1) || IsPortal(world, x, y, z + 1);
        if (alongX && alongZ)
            return false;

        int bottom = y;
        while (IsPortal(world, x, bottom - 1, z))
        {
            bottom--;
        }
        if (!IsObsidian(world, x, bottom - 1, z))
            return false;

        int height = 1;
        while (height < 4 && IsPortal(world, x, bottom + height, z))
        {
            height++;
        }
        if (height != 3 || !IsObsidian(world, x, bottom + 3, z))
            return false;

        int dx = alongX ? 1 : 0, dz = alongX ? 0 : 1;
        return IsObsidian(world, x + dx, y, z + dz) && IsPortal(world, x - dx, y, z - dz)
               || IsObsidian(world, x - dx, y, z - dz) && IsPortal(world, x + dx, y, z + dz);
    }

    public override void OnPlaced(World world, int x, int y, int z) => world.Portals.Add(new Vector3i(x, y, z));

    public override void OnRemoved(World world, int x, int y, int z) => world.Portals.Remove(new Vector3i(x, y, z));

    public override void OnEntityCollided(World world, int x, int y, int z, Entity entity)
    {
        if (entity is not Player { Vehicle: null } player)
            return;

        player.SetInPortal();
        // Older portals join the index once stood in
        world.Portals.Add(new Vector3i(x, y, z));
    }

    public override void RandomDisplayTick(World world, int x, int y, int z, Random random)
    {
        if (random.Next(100) == 0)
        {
            GameContext.Current?.PlayEffect(EffectId.PortalHum, new Vector3i(x, y, z), 0);
        }

        bool runsAlongX = world.GetBlock(x - 1, y, z) == BlockType.NetherPortal || world.GetBlock(x + 1, y, z) == BlockType.NetherPortal;
        for (int i = 0; i < 4; i++)
        {
            GameContext.Current?.ParticleSystem?.SpawnPortalParticle(new Vector3(x, y, z), runsAlongX);
        }
    }

    public static (Vector3 Min, Vector3 Max) GetLocalBounds(World world, int x, int y, int z) =>
        RunsAlongX(world, x, y, z)
            ? (new Vector3(0f, 0f, 0.375f), new Vector3(1f, 1f, 0.625f))
            : (new Vector3(0.375f, 0f, 0f), new Vector3(0.625f, 1f, 1f));

    public static bool RunsAlongX(World world, int x, int y, int z) =>
        IsPortal(world, x - 1, y, z) || IsPortal(world, x + 1, y, z);

    private static bool IsPortal(World world, int x, int y, int z) => world.GetBlock(x, y, z) == BlockType.NetherPortal;

    private static bool IsObsidian(World world, int x, int y, int z) => world.GetBlock(x, y, z) == BlockType.Obsidian;
}