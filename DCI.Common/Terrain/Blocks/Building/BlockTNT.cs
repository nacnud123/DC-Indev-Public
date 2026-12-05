using DCI.Core;
using DCI.GameEntity;
using DCI.Rendering;
using DCI.Terrain.Voltite;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

/// <summary>Drops as an item when mined; flint and steel, fire, Voltite power or another blast light it instead</summary>
public class BlockTNT : Block
{
    public override BlockType Type => BlockType.TNT;
    public override string Name => "TNT";
    public override float Hardness => 0.0f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Grass;

    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(7, 4);
    public override TextureCoords BottomTextureCoords => UvHelper.FromTileCoords(7, 4);
    public override TextureCoords SideTextureCoords => UvHelper.FromTileCoords(6, 4);

    public override int TickRate => 1;

    public static void Ignite(World world, int x, int y, int z, int fuseTicks = TntEntity.FUSE_TICKS)
    {
        // A connected client leaves this to the server, which sends the lit TNT back
        if (GameContext.Current == null || world.ServerDrivenBlockTicks || world.GetBlock(x, y, z) != BlockType.TNT)
            return;

        world.SetBlock(x, y, z, BlockType.Air);
        world.AddEntity(new TntEntity(new Vector3(x + .5f, y, z + .5f), fuseTicks));
    }

    public static void IgniteFromBlast(World world, int x, int y, int z, Random random) =>
        Ignite(world, x, y, z, TntEntity.FUSE_TICKS / 8 + random.Next(TntEntity.FUSE_TICKS / 4));

    /// <summary>Placed onto power: checked next tick, since igniting would remove it while it's still being placed</summary>
    public override void OnPlaced(World world, int x, int y, int z) => world.ScheduleBlockTick(x, y, z);

    public override void ScheduledTick(World world, int x, int y, int z, Random random)
    {
        if (VoltiteEngine.IsIndirectlyPowered(world, x, y, z))
        {
            Ignite(world, x, y, z);
        }
    }
}
