using DCI.Core;
using DCI.GameEntity.AI;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Interaction;

public class BlockBed : Block
{
    public override MeshShape MeshShape => MeshShape.Bed;

    public override BlockType Type => BlockType.Bed;
    public override int MaxStackSize => 1;
    public override string Name => "Bed";
    /// <summary>Meshed per half and face by ChunkMeshBuilder.AddBed, since head and foot need their own tiles</summary>
    public override RenderingType RenderType => RenderingType.Flat;
    public override bool IsSolid => true;
    public override Vector3 BoundsMax => new(1f, MATTRESS_HEIGHT, 1f);
    public override float Hardness => 0.2f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Wool;

    /// <summary>Lets light reach the bed's own cell (AddBed samples it there) and keeps neighbours from culling against it</summary>
    public override int LightOpacity => 0;
    public override ItemStack? GetDrop(byte metadata) => (metadata & 8) == 0 ? ItemStack.FromBlock(BlockType.Bed) : null;

    /// <summary>Atlas tiles for each role; FromTileCoords rows count from the bottom of world.png</summary>
    public static readonly TextureCoords FootSideTex = UvHelper.FromTileCoords(7, 6);
    public static readonly TextureCoords HeadSideTex = UvHelper.FromTileCoords(8, 6);
    public static readonly TextureCoords FootTopTex = UvHelper.FromTileCoords(9, 6);
    public static readonly TextureCoords HeadTopTex = UvHelper.FromTileCoords(10, 6);
    public static readonly TextureCoords FootEndTex = UvHelper.FromTileCoords(11, 6);
    public static readonly TextureCoords HeadEndTex = UvHelper.FromTileCoords(12, 6);
    public static readonly TextureCoords BottomTexture = UvHelper.FromTileCoords(4, 2);

    public override TextureCoords TopTextureCoords => HeadTopTex;

    public override bool UsesItemAtlas => true;
    public override TextureCoords ItemIconTextureCoords => UvHelper.FromTileCoords(6, 7);

    public static (int dx, int dz) FacingOffset(int meta) => (meta & 3) switch
    {
        0 => (0, -1),
        1 => (0, 1),
        2 => (1, 0),
        _ => (-1, 0),
    };

    public const float MATTRESS_HEIGHT = 9f / 16f;

    public static Vector3i HeadOf(World world, Vector3i pos)
    {
        int meta = world.GetMetadata(pos);
        if ((meta & 8) != 0)
            return pos;

        var (dx, dz) = FacingOffset(meta);
        return new Vector3i(pos.X - dx, pos.Y, pos.Z - dz);
    }

    public static Vector3 ExitPosition(World world, Vector3i head, Vector3 headToFoot)
    {
        var foot = new Vector3i(head.X + (int)headToFoot.X, head.Y, head.Z + (int)headToFoot.Z);

        foreach (var half in (ReadOnlySpan<Vector3i>)[head, foot])
        {
            for (int ox = -1; ox <= 1; ox++)
            {
                for (int oz = -1; oz <= 1; oz++)
                {
                    int x = half.X + ox, y = half.Y, z = half.Z + oz;
                    if (world.GetBlock(x, y, z) == BlockType.Air && world.GetBlock(x, y + 1, z) == BlockType.Air
                        && BlockRegistry.IsSolid(world.GetBlock(x, y - 1, z)))
                        return new Vector3(x + 0.5f, y, z + 0.5f);
                }
            }
        }

        return new Vector3(head.X + 0.5f, head.Y + MATTRESS_HEIGHT, head.Z + 0.5f);
    }

    /// <summary>Uses the old metadata to find the other half, since SetBlock has already cleared it</summary>
    public override void OnRemoved(World world, int x, int y, int z, byte oldMetadata)
    {
        bool isHead = (oldMetadata & 8) != 0;
        var (dx, dz) = FacingOffset(oldMetadata);

        // FacingOffset runs from head to foot, so the partner is one step that way from the head, or back from the foot
        int ox = isHead ? x + dx : x - dx;
        int oz = isHead ? z + dz : z - dz;

        if (world.GetBlock(ox, y, oz) == BlockType.Bed)
        {
            world.SetBlock(ox, y, oz, BlockType.Air);
        }
    }

    public override bool OnRightClick(World world, int x, int y, int z)
    {
        if (GameContext.Current.GetWorld.IsNether)
        {
            world.SetBlock(x, y, z, BlockType.Air);
            ExplosionUtil.Trigger(world, new Vector3(x + .5f, y + .5f, z + .5f), size: 5f);
            return true;
        }
        
        if (!IsNight(GameContext.Current.TimeOfDay))
        {
            GameContext.Current.ShowTransient("You can only sleep at night", 2f);
            return true;
        }

        if (HostileMobWithin(world, 8f, x, y, z))
        {
            GameContext.Current.ShowTransient("You may not rest now, there are monsters nearby", 2f);
            return true;
        }

        var player = GameContext.Current.GetPlayer;
        player.SpawnPoint = new Vector3i(x, y + 1, z);
        GameContext.Current.StartSleeping(new Vector3i(x, y, z));
        return true;
    }

    private static bool IsNight(float timeOfDay) => timeOfDay is > .5f and < .9f;

    private static bool HostileMobWithin(World world, float radius, int x, int y, int z)
    {
        var center = new Vector3(x, y, z);
        foreach (var e in world.Entities)
        {
            if (e.CurrentAI is HostileEntityAi && (e.Position - center).LengthSquared() < radius * radius)
                return true;
        }

        return false;
    }
}
