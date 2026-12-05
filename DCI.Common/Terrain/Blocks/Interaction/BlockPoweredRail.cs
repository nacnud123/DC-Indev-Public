using DCI.Items;
using DCI.Rendering;
using DCI.Terrain.Voltite;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Interaction;

public class BlockPoweredRail : Block
{
    public override MeshShape MeshShape => MeshShape.Rail;

    public override (Vector3 Min, Vector3 Max) GetBounds(World world, int x, int y, int z) =>
        Box(GetLocalBounds(world.GetMetadata(x, y, z)));

    public override BlockType Type => BlockType.PoweredRail;
    public override string Name => "Powered Rail";
    public override RenderingType RenderType => RenderingType.Flat;
    public override bool IsSolid => false;
    public override int LightOpacity => 0;
    public override float Hardness => 0.7f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Stone;
    public override bool NeedsSupportBelow => true;
    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(BlockType.PoweredRail);
    public override int TickRate => 1;

    public override TextureCoords SideTextureCoords => UvHelper.FromTileCoords(7, 7);
    public override TextureCoords InventoryTextureCoords => SideTextureCoords;

    public const int POWERED_BIT = 8;
    public static bool IsPowered(int meta) => (meta & POWERED_BIT) != 0;
    public static int Shape(int meta) => meta & 7;

    public static (float x0, float y0, float z0, float x1, float y1, float z1) GetLocalBounds(int meta) =>
        BlockRail.GetLocalBounds(Shape(meta));

    public override void OnPlaced(World world, int x, int y, int z)
    {
        BlockRail.FixNeighborShapes(world, x, y, z);

        // Checks itself on placement, since voltite only wakes blocks touching a source
        world.ScheduleBlockTick(x, y, z);
    }

    private const int MAX_CHAIN = 12;

    public override void ScheduledTick(World world, int x, int y, int z, Random random)
    {
        int meta = world.GetMetadata(x, y, z);
        int shape = Shape(meta);
        bool powered = VoltiteEngine.IsPositionPowered(world, x, y, z) || IsChainPowered(world, x, y, z, shape);
        if (powered != IsPowered(meta))
        {
            world.SetMetadata(x, y, z, (byte)(powered ? meta | POWERED_BIT : meta & ~POWERED_BIT));
            world.SetChunkAsModified(x, y, z);

            // Ripples the change outward to the rails along this line, which nothing else schedules
            var (dx, dz) = Axis(shape);
            foreach (var (sx, sz) in new[] { (dx, dz), (-dx, -dz) })
            {
                ScheduleIfPoweredRail(world, x + sx, y, z + sz);
                ScheduleIfPoweredRail(world, x + sx, y + 1, z + sz);
                ScheduleIfPoweredRail(world, x + sx, y - 1, z + sz);
            }
        }
    }

    private static void ScheduleIfPoweredRail(World world, int x, int y, int z)
    {
        if (world.GetBlock(x, y, z) == BlockType.PoweredRail)
        {
            world.ScheduleBlockTick(x, y, z);
        }
    }

    private static (int dx, int dz) Axis(int shape) =>
        shape is BlockRail.FLAT_EW or BlockRail.ASCEND_E or BlockRail.ASCEND_W ? (1, 0) : (0, 1);

    private static bool IsChainPowered(World world, int x, int y, int z, int shape)
    {
        var (dx, dz) = Axis(shape);
        return WalkChain(world, x, y, z, dx, dz) || WalkChain(world, x, y, z, -dx, -dz);
    }

    private static bool WalkChain(World world, int x, int y, int z, int dx, int dz)
    {
        int cx = x, cy = y, cz = z;

        for (int i = 0; i < MAX_CHAIN; i++)
        {
            int nx = cx + dx, nz = cz + dz;
            int ny = world.GetBlock(nx, cy, nz) == BlockType.PoweredRail ? cy
                : world.GetBlock(nx, cy + 1, nz) == BlockType.PoweredRail ? cy + 1
                : world.GetBlock(nx, cy - 1, nz) == BlockType.PoweredRail ? cy - 1
                : int.MinValue;

            if (ny == int.MinValue)
                return false;

            if (VoltiteEngine.IsPositionPowered(world, nx, ny, nz))
                return true;

            cx = nx; cy = ny; cz = nz;
        }

        return false;
    }
}