using DCI.GameEntity;
using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain.Voltite;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Voltite;

public class BlockPistonHead : Block
{
    public override MeshShape MeshShape => MeshShape.PistonHead;

    public override void AddCollisionBoxes(World world, int x, int y, int z, List<Aabb> into)
    {
        var at = new Vector3(x, y, z);
        foreach (var (min, max) in LocalBoxes(Facing(world.GetMetadata(x, y, z))))
            into.Add(new Aabb(at + min, at + max));
    }

    public override BlockType Type => BlockType.PistonHead;
    public override string Name => "Piston Head";
    public override float Hardness => 0.5f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Stone;
    public override ToolType PreferredTool => ToolType.Pickaxe;
    public override bool ShowInInventory => false;
    public override int LightOpacity => 0;
    public override bool IsTransparent => true;

    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(6, 8);
    public override TextureCoords SideTextureCoords => UvHelper.FromTileCoords(6, 8);

    public const int STICKY_BIT = 8;
    public static int Facing(int meta) => meta & BlockPiston.FACING_MAX;
    public static bool IsSticky(int meta) => (meta & STICKY_BIT) != 0;

    public override ItemStack? GetDrop(byte metadata) => null;

    public override void OnRemoved(World world, int x, int y, int z, byte oldMetadata)
    {
        var basePos = Facing6.Offset(new Vector3i(x, y, z),
            Facing6.FromDirection(Directions.Opposite(Facing6.ToDirection(Facing(oldMetadata)))));

        var t = world.GetBlock(basePos.X, basePos.Y, basePos.Z);
        if (t is not (BlockType.Piston or BlockType.StickyPiston))
            return;

        // Still extended means something else broke the head, so the base drops too
        int meta = world.GetMetadata(basePos.X, basePos.Y, basePos.Z);
        if (!BlockPiston.IsExtended(meta) || world.ServerDrivenBlockTicks)
            return;

        world.SetBlock(basePos.X, basePos.Y, basePos.Z, BlockType.Air);
        world.SetChunkAsModified(basePos.X, basePos.Y, basePos.Z);
        GameContext.Current?.ParticleSystem?.SpawnBlockBreakParticles(new Vector3(basePos.X, basePos.Y, basePos.Z), t);
        world.DropBlockItem(basePos.X, basePos.Y, basePos.Z, t, (byte)meta);
    }

    public static (Vector3 Min, Vector3 Max)[] LocalBoxes(int facing)
    {
        const float PLATE = 4f / 16f, LO = 6f / 16f, HI = 10f / 16f;

        (Vector3, Vector3) Along(float a0, float a1, float b0, float b1) => Directions.All[facing] switch
        {
            Direction.East => (new Vector3(a0, b0, b0), new Vector3(a1, b1, b1)),
            Direction.West => (new Vector3(1f - a1, b0, b0), new Vector3(1f - a0, b1, b1)),
            Direction.Up => (new Vector3(b0, a0, b0), new Vector3(b1, a1, b1)),
            Direction.Down => (new Vector3(b0, 1f - a1, b0), new Vector3(b1, 1f - a0, b1)),
            Direction.South => (new Vector3(b0, b0, a0), new Vector3(b1, b1, a1)),
            _ => (new Vector3(b0, b0, 1f - a1), new Vector3(b1, b1, 1f - a0)),
        };

        var plate = Along(1f - PLATE, 1f, 0f, 1f);
        var rod = Along(0f, 1f - PLATE, LO, HI);
        return [plate, rod];
    }
}