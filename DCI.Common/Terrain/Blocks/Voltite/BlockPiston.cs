using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Rendering;
using DCI.Terrain.Voltite;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Voltite;

public class BlockPiston : Block
{
    public override MeshShape MeshShape => MeshShape.Piston;

    private readonly BlockType mType;
    private readonly string mName;
    private readonly bool mIsSticky;

    public BlockPiston(BlockType type, string name, bool sticky)
    {
        mType = type;
        mName = name;
        mIsSticky = sticky;
    }

    public override BlockType Type => mType;
    public override string Name => mName;
    public override float Hardness => .5f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Stone;
    public override ToolType PreferredTool => ToolType.Pickaxe;
    public override int TickRate => 1;

    /// <summary>0 so neighbors always draw their face here, since the block shrinks when extended (same tradeoff as stairs/slabs/cake)</summary>
    public override int LightOpacity => 0;

    public override TextureCoords TopTextureCoords =>
        mIsSticky ? UvHelper.FromTileCoords(9, 8) : UvHelper.FromTileCoords(8, 8);

    public override TextureCoords SideTextureCoords => UvHelper.FromTileCoords(6, 8);
    public override TextureCoords BottomTextureCoords => UvHelper.FromTileCoords(7, 8);

    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(mType);

    public const int FACING_MAX = 7;
    public const int EXTENDED_BIT = 8;

    public static int Facing(int meta) => meta & FACING_MAX;
    public static bool IsExtended(int meta) => (meta & EXTENDED_BIT) != 0;

    public override void OnPlaced(World world, int x, int y, int z) => world.ScheduleBlockTick(x, y, z);

    public override void OnRemoved(World world, int x, int y, int z, byte oldMetadata)
    {
        if(!IsExtended(oldMetadata))
            return;
        
        var head = Facing6.Offset(new Vector3i(x, y, z), Facing(oldMetadata));
        if(world.GetBlock(head.X, head.Y, head.Z) == BlockType.PistonHead)
        {
            world.SetBlock(head.X, head.Y, head.Z, BlockType.Air);
        }
    }

    public override void ScheduledTick(World world, int x, int y, int z, Random random)
    {
        var here = new Vector3i(x, y, z);
        int meta = world.GetMetadata(x, y, z);
        int facing = Facing(meta);

        bool wantsOut = IsPoweredNotFromFront(world, here, facing);
        bool isOut = IsExtended(meta);

        if (wantsOut && !isOut)
        {
            TryExtend(world, here, facing);
        }
        else if (!wantsOut && isOut)
        {
            Retract(world, here, facing);
        }
    }

    private static bool IsPoweredNotFromFront(World world, Vector3i pos, int facing)
    {
        var front = Facing6.ToDirection(facing);

        foreach (var dir in Directions.All)
        {
            if (dir == front)
                continue;

            var n = Directions.Offset(pos, dir);
            if (VoltiteEngine.GetEmittedPower(world, n.X, n.Y, n.Z, Directions.Opposite(dir)) > 0 ||
                VoltiteEngine.IsStronglyPowered(world, n))
                return true;
        }

        var above = Directions.Offset(pos, Direction.Up);
        foreach (var dir in Directions.All)
        {
            if(dir == Direction.Down)
                continue;

            var n = Directions.Offset(above, dir);
            if (VoltiteEngine.GetEmittedPower(world, n.X, n.Y, n.Z, Directions.Opposite(dir)) > 0 ||
                VoltiteEngine.IsStronglyPowered(world, n))
                return true;
        }

        return false;
    }
    
    private void TryExtend(World world, Vector3i pos, int facing)
    {
        var line = PistonRules.CollectPush(world, pos, facing, out var free);
        if(line == null)
            return;

        Crush(world, free);

        var dir = Facing6.ToDirection(facing);
        for (int i = line.Count - 1; i >= 0; i--)
        {
            var from = line[i];
            var to = Directions.Offset(from, dir);

            var type = world.GetBlock(from.X, from.Y, from.Z);
            byte meta = (byte)world.GetMetadata(from.X, from.Y, from.Z);

            world.SetBlock(to.X, to.Y, to.Z, type);
            world.SetMetadata(to.X, to.Y, to.Z, meta);
            world.SetBlock(from.X, from.Y, from.Z, BlockType.Air);
            world.SetChunkAsModified(to.X, to.Y, to.Z);
        }

        var headPos = Facing6.Offset(pos, facing);
        world.SetBlock(headPos.X, headPos.Y, headPos.Z, BlockType.PistonHead);
        world.SetMetadata(headPos.X, headPos.Y, headPos.Z, (byte)(facing | (mIsSticky ? BlockPistonHead.STICKY_BIT : 0)));
        world.SetChunkAsModified(headPos.X, headPos.Y, headPos.Z);

        int baseMeta = world.GetMetadata(pos.X, pos.Y, pos.Z);
        world.SetMetadata(pos.X, pos.Y, pos.Z, (byte)(baseMeta | EXTENDED_BIT));
        world.SetChunkAsModified(pos.X, pos.Y, pos.Z);
        
        PushEntities(world, line, headPos, dir);

        foreach (var from in line)
        {
            DropIfUnsupported(world, Directions.Offset(from, dir));
        }

        GameContext.Current.PlayEffect(EffectId.PistonOut, pos, facing | (line.Count << 3));
    }

    private void Retract(World world, Vector3i pos, int facing)
    {
        var headPos = Facing6.Offset(pos, facing);
        var dir = Facing6.ToDirection(facing);

        var pullFrom = Directions.Offset(headPos, dir);
        BlockType pullType = BlockType.Air;
        byte pullMeta = 0;
        bool pull = false;

        if (mIsSticky && PistonRules.InBounds(pullFrom))
        {
            pullType = world.GetBlock(pullFrom.X, pullFrom.Y, pullFrom.Z);
            pullMeta = (byte)world.GetMetadata(pullFrom.X, pullFrom.Y, pullFrom.Z);
            pull = pullType != BlockType.Air && !PistonRules.IsCrushable(pullType) &&
                   !PistonRules.IsImmovable(world, pullFrom.X, pullFrom.Y, pullFrom.Z, pullType);
        }

        int baseMeta = world.GetMetadata(pos.X, pos.Y, pos.Z);
        world.SetMetadata(pos.X, pos.Y, pos.Z, (byte)(baseMeta & ~EXTENDED_BIT));
        world.SetChunkAsModified(pos.X, pos.Y, pos.Z);
        
        if(world.GetBlock(headPos.X, headPos.Y, headPos.Z) == BlockType.PistonHead)
        {
            world.SetBlock(headPos.X, headPos.Y, headPos.Z, BlockType.Air);
        }

        if (pull)
        {
            world.SetBlock(headPos.X, headPos.Y, headPos.Z, pullType);
            world.SetMetadata(headPos.X, headPos.Y, headPos.Z, pullMeta);
            world.SetBlock(pullFrom.X, pullFrom.Y, pullFrom.Z, BlockType.Air);
            world.SetChunkAsModified(headPos.X, headPos.Y, headPos.Z);

            DropIfUnsupported(world, headPos);
            FallingBlockEntity.CollapseColumnAbove(world, pullFrom);
        }
        else
        {
            FallingBlockEntity.CollapseColumnAbove(world, headPos);
        }
        
        GameContext.Current.PlayEffect(EffectId.PistonIn, pos, facing | (pull ? 1 << 7 : 0));
    }

    /// <summary>Drops moved sand/gravel over a gap, with its stack, since pistons don't trigger gravity.</summary>
    private static void DropIfUnsupported(World world, Vector3i cell)
    {
        if (!BlockRegistry.IsGravityBlock(world.GetBlock(cell.X, cell.Y, cell.Z)) ||
            BlockRegistry.IsSolid(world.GetBlock(cell.X, cell.Y - 1, cell.Z)))
            return;

        FallingBlockEntity.SpawnFrom(world, cell);
        FallingBlockEntity.CollapseColumnAbove(world, cell);
    }

    private static void Crush(World world, Vector3i cell)
    {
        var t = world.GetBlock(cell.X, cell.Y, cell.Z);
        if(t == BlockType.Air)
            return;
        
        if(!BlockRegistry.IsFluid(t) && BlockRegistry.GetDrop(t, (byte)world.GetMetadata(cell.X, cell.Y, cell.Z)) is { } drop)
        {
            DroppedItemEntity.SpawnEach(world, new Vector3(cell.X + .5f, cell.Y + .5f, cell.Z + .5f), drop, spread: 0.7f);
        }
        
        world.SetBlock(cell.X, cell.Y, cell.Z, BlockType.Air);
    }

    private static void PushEntities(World world, List<Vector3i> moved, Vector3i headCell, Direction dir)
    {
        var push = Facing6.ToVector(Facing6.FromDirection(dir));

        var cells = new List<Vector3i>(moved.Count + 1) { headCell };
        foreach (var m in moved)
        {
            cells.Add(Directions.Offset(m, dir));
        }

        // Players aren't in world.Entities, so they're pushed from their own list
        foreach (var e in world.Entities.Concat<Entity>(world.Players))
        {
            if(!e.IsAlive)
                continue;

            var box = e.GetBoundingBox();
            foreach (var c in cells)
            {
                var cellBox = new Aabb(new Vector3(c.X, c.Y, c.Z), new Vector3(c.X + 1f, c.Y + 1f, c.Z + 1f));
                if(!box.Intersects(cellBox))
                    continue;

                e.Position += push * 1.05f;

                if (e is Player player)
                {
                    GameContext.Current.OnPlayerPushed(player);
                }

                break;
            }
        }
    }
    
}