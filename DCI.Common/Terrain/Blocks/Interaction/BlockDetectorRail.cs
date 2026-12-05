using DCI.GameEntity;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain.Voltite;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Interaction;

public class BlockDetectorRail : Block
{
    public override MeshShape MeshShape => MeshShape.Rail;

    public override (Vector3 Min, Vector3 Max) GetBounds(World world, int x, int y, int z) =>
        Box(GetLocalBounds(world.GetMetadata(x, y, z)));

    public override BlockType Type => BlockType.DetectorRail;
    public override string Name => "Detector Rail";
    public override RenderingType RenderType => RenderingType.Flat;
    public override bool IsSolid => false;
    public override int LightOpacity => 0;
    public override float Hardness => 0.7f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Stone;
    public override bool NeedsSupportBelow => true;
    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(BlockType.DetectorRail);
    public override int TickRate => 5;

    public override TextureCoords? SideOverlayTextureCoords => UvHelper.FromTileCoords(8, 7);
    public override TextureCoords? InventoryTextureCoords => SideOverlayTextureCoords;

    public const int ON_BIT = 8;
    public static bool IsOn(int meta) => (meta & ON_BIT) != 0;
    public static int Shape(int meta) => meta & 7;
    
    public static (float x0, float y0, float z0, float x1, float y1, float z1) GetLocalBounds(int meta) =>
        BlockRail.GetLocalBounds(Shape(meta));

    public override void OnPlaced(World world, int x, int y, int z) => BlockRail.FixNeighborShapes(world, x, y, z);

    public override void OnEntityInside(World world, int x, int y, int z, Entity entity)
    {
        if(entity is not MinecartEntity || !entity.IsAlive)
            return;

        int meta = world.GetMetadata(x, y, z);
        if(IsOn(meta))
            return;

        Set(world, x, y, z, meta, on: true);
        world.ScheduleBlockTick(x, y, z);
    }

    public override void ScheduledTick(World world, int x, int y, int z, Random random)
    {
        int meta = world.GetMetadata(x, y, z);
        if(!IsOn(meta))
            return;

        var cell = new Aabb(new Vector3(x, y, z), new Vector3(x + 1f, y + .6f, z + 1f));
        bool occupied =
            world.Entities.Any(e => e is MinecartEntity && e.IsAlive && e.GetBoundingBox().Intersects(cell));

        if (occupied)
        {
            world.ScheduleBlockTick(x, y, z);
        }
        else
        {
            Set(world, x, y, z, meta, on: false);
        }
    }

    private static void Set(World world, int x, int y, int z, int meta, bool on)
    {
        world.SetMetadata(x, y, z, (byte)(on ? meta | ON_BIT : meta & ~ON_BIT));
        world.SetChunkAsModified(x, y, z);
        VoltiteEngine.NotifyNeighbors(world, x, y, z);
    }
}