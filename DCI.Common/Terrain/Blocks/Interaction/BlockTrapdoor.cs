using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain.Voltite;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Interaction;

public class BlockTrapdoor : Block
{
    public override MeshShape MeshShape => MeshShape.Trapdoor;

    public override (Vector3 Min, Vector3 Max) GetBounds(World world, int x, int y, int z) =>
        Box(GetLocalBounds(world.GetMetadata(x, y, z)));

    public override BlockType Type => BlockType.Trapdoor;
    public override string Name => "Trapdoor";
    public override RenderingType RenderType => RenderingType.Flat;
    public override float Hardness => 3f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Wooden;
    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(BlockType.Trapdoor);
    public override int TickRate => 1;

    public override TextureCoords SideTextureCoords => UvHelper.FromTileCoords(0, 7);
    public override TextureCoords InventoryTextureCoords => SideTextureCoords;

    public override int LightOpacity => 0;

    public const int OPEN_BIT = 4;
    public static bool IsOpen(int meta) => (meta & OPEN_BIT) != 0;

    public override bool IsSolid => true;
    public override Vector3 BoundsMax => new(1f, 3f / 16f, 1f);

    public static (float x0, float y0, float z0, float x1, float y1, float z1) GetLocalBounds(int meta)
    {
        const float THICK = 3f / 16f;
        if (!IsOpen(meta))
            return (0f, 0f, 0f, 1f, THICK, 1f);

        return (meta & 3) switch
        {
            0 => (0f, 0f, 0f, 1f, 1f, THICK),
            1 => (0f, 0f, 1f - THICK, 1f, 1f, 1f),
            2 => (1f - THICK, 0f, 0f, 1f, 1f, 1f),
            _ => (0f, 0f, 0f, THICK, 1f, 1f),
        };
    }

    public override bool OnRightClick(World world, int x, int y, int z)
    {
        int meta = world.GetMetadata(x, y, z);
        world.SetMetadata(x, y, z, (byte)(meta ^ OPEN_BIT));
        world.SetChunkAsModified(x, y, z);
        GameContext.Current?.AudioManager?.PlayBlockContactSound(BlockBreakMaterial.Wooden);
        return true;
    }

    public override void ScheduledTick(World world, int x, int y, int z, Random random)
    {
        bool powered = VoltiteEngine.IsPositionPowered(world, x, y, z);
        int meta = world.GetMetadata(x, y, z);
        if (powered != IsOpen(meta))
        {
            world.SetMetadata(x, y, z, (byte)(powered ? meta | OPEN_BIT : meta & ~OPEN_BIT));
            world.SetChunkAsModified(x, y, z);
        }
    }
}
