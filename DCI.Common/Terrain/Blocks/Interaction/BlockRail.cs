using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Interaction;

public class BlockRail : Block
{
    public override MeshShape MeshShape => MeshShape.Rail;

    public override (Vector3 Min, Vector3 Max) GetBounds(World world, int x, int y, int z) =>
        Box(GetLocalBounds(world.GetMetadata(x, y, z)));

    public override BlockType Type => BlockType.Rail;
    public override string Name => "Rail";

    public override RenderingType RenderType =>
        RenderingType.Flat;

    public override bool IsSolid => false;
    public override int LightOpacity => 0;
    public override float Hardness => 0.7f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Stone;

    public override bool NeedsSupportBelow => true;

    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(BlockType.Rail);
    public override TextureCoords SideTextureCoords => UvHelper.FromTileCoords(4, 7);
    public override TextureCoords InventoryTextureCoords => SideTextureCoords;

    public static (float x0, float y0, float z0, float x1, float y1, float z1) GetLocalBounds(int shape)
    {
        const float THIN = 1f / 16f;
        return IsAscending(shape) ? (0f, 0f, 0f, 1f, 1f, 1f) : (0f, 0f, 0f, 1f, THIN, 1f);
    }

    public const int FLAT_NS = 0, FLAT_EW = 1;
    public const int ASCEND_N = 2, ASCEND_S = 3, ASCEND_E = 4, ASCEND_W = 5;
    public const int CURVE_NE = 6, CURVE_NW = 7, CURVE_SE = 8, CURVE_SW = 9;

    public static bool IsAscending(int shape) => shape is ASCEND_N or ASCEND_S or ASCEND_E or ASCEND_W;
    public static bool IsCurve(int shape) => shape is CURVE_NE or CURVE_NW or CURVE_SE or CURVE_SW;

    private const bool DEBUG = true;

    public override void OnPlaced(World world, int x, int y, int z)
    {
        FixNeighborShapes(world, x, y, z);
    }

    /// <summary>The rail's centerline as two local endpoints; minecart physics follows this line, and its Y tells a slope's direction</summary>
    public static (Vector3 a, Vector3 b) GetCenterline(int shape) => shape switch
    {
        FLAT_NS => (new Vector3(0.5f, 0f, 0f), new Vector3(0.5f, 0f, 1f)),
        FLAT_EW => (new Vector3(0f, 0f, 0.5f), new Vector3(1f, 0f, 0.5f)),
        ASCEND_N => (new Vector3(0.5f, 1f, 0f), new Vector3(0.5f, 0f, 1f)),
        ASCEND_S => (new Vector3(0.5f, 0f, 0f), new Vector3(0.5f, 1f, 1f)),
        ASCEND_E => (new Vector3(0f, 0f, 0.5f), new Vector3(1f, 1f, 0.5f)),
        ASCEND_W => (new Vector3(1f, 0f, 0.5f), new Vector3(0f, 1f, 0.5f)),
        CURVE_NE => (new Vector3(0.5f, 0f, 0f), new Vector3(1f, 0f, 0.5f)),
        CURVE_NW => (new Vector3(0.5f, 0f, 0f), new Vector3(0f, 0f, 0.5f)),
        CURVE_SE => (new Vector3(0.5f, 0f, 1f), new Vector3(1f, 0f, 0.5f)),
        _ /* CURVE_SW */ => (new Vector3(0.5f, 0f, 1f), new Vector3(0f, 0f, 0.5f)),
    };

    public static int ChooseShape(World world, int x, int y, int z, float cameraYawDegrees)
    {
        // A rail one block higher in a neighbouring column makes this one slope up to it, before flat or curved shapes
        if (HasRail(world, x, y + 1, z - 1)) 
            return LogShape(x, y, z, ASCEND_N, "up-neighbor to north");
        
        if (HasRail(world, x, y + 1, z + 1)) 
            return LogShape(x, y, z, ASCEND_S, "up-neighbor to south");
        
        if (HasRail(world, x + 1, y + 1, z)) 
            return LogShape(x, y, z, ASCEND_E, "up-neighbor to east");
        
        if (HasRail(world, x - 1, y + 1, z)) 
            return LogShape(x, y, z, ASCEND_W, "up-neighbor to west");

        // Connected if the neighbour is at the same level or one below (the bottom of a slope up to here)
        bool n = ConnectsToward(world, x, y, z, 0, -1), s = ConnectsToward(world, x, y, z, 0, 1);
        bool e = ConnectsToward(world, x, y, z, 1, 0), w = ConnectsToward(world, x, y, z, -1, 0);

        if ((n || s) && !(e || w)) return LogShape(x, y, z, FLAT_NS, "n/s only");
        if ((e || w) && !(n || s)) return LogShape(x, y, z, FLAT_EW, "e/w only");
        if (n && e) return LogShape(x, y, z, CURVE_NE, "n+e");
        if (n && w) return LogShape(x, y, z, CURVE_NW, "n+w");
        if (s && e) return LogShape(x, y, z, CURVE_SE, "s+e");
        if (s && w) return LogShape(x, y, z, CURVE_SW, "s+w");

        float yaw = ((cameraYawDegrees % 360f) + 360f) % 360f;
        bool facingNS = yaw is < 45f or >= 315f or (>= 135f and <= 225f);
        return LogShape(x, y, z, facingNS ? FLAT_NS : FLAT_EW, $"no neighbors, yaw={yaw:F0}");
    }

    private static int LogShape(int x, int y, int z, int shape, string reason)
    {
        return shape;
    }

    private static bool HasRail(World world, int x, int y, int z) => world.GetBlock(x, y, z) is var t && IsRailBlock(t);

    private static bool ConnectsToward(World world, int x, int y, int z, int dx, int dz) =>
        HasRail(world, x + dx, y, z + dz) || HasRail(world, x + dx, y + 1, z + dz) ||
        HasRail(world, x + dx, y - 1, z + dz);

    public static void FixNeighborShapes(World world, int x, int y, int z)
    {
        foreach (var (dx, dz) in new (int, int)[] { (0, -1), (0, 1), (1, 0), (-1, 0) })
        {
            int nx = x + dx, nz = z + dz;

            // Same level or one below, since a rail placed higher can turn a neighbour below into the foot of a slope
            foreach (int ny in new[] { y, y - 1 })
            {
                if (world.GetBlock(nx, ny, nz) != BlockType.Rail)
                    continue;

                int oldShape = world.GetMetadata(nx, ny, nz);
                if (IsAscending(oldShape))
                {
                    continue; // a placed slope is never reshaped into a curve
                }

                int newShape =
                    ChooseShape(world, nx, ny, nz,
                        0f); // yaw only matters with zero rail neighbors, which can't be true here
                if (newShape != oldShape)
                {
                    world.SetMetadata(nx, ny, nz, (byte)newShape);
                    world.SetChunkAsModified(nx, ny, nz);
                }
            }
        }
    }

    public static bool IsRailBlock(BlockType t) =>
        t is BlockType.Rail or BlockType.PoweredRail or BlockType.DetectorRail;

    public static bool IsStraightOnly(BlockType t) => t is BlockType.PoweredRail or BlockType.DetectorRail;
}