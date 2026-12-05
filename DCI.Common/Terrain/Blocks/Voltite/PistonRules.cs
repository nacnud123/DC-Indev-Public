using DCI.Terrain.Voltite;

namespace DCI.Terrain.Blocks.Voltite;

public static class PistonRules
{
    public const int MAX_PUSH = 12;

    public static bool IsCrushable(BlockType t)
    {
        if (t == BlockType.Air)
            return true;

        if (t == BlockType.PistonHead)
            return false;

        var block = BlockRegistry.Get(t);
        return block.IsReplaceable || block.IsFluid ||
               (!block.IsSolid && t != BlockType.Piston && t != BlockType.StickyPiston);
    }

    public static bool IsImmovable(World world, int x, int y, int z, BlockType t)
    {
        switch (t)
        {
            case BlockType.Bedrock:
            case BlockType.Obsidian:
            case BlockType.PistonHead:
            case BlockType.Chest:
            case BlockType.DoubleChest:
            case BlockType.Furnace:
            case BlockType.FurnaceLit:
            case BlockType.Dispenser:
            case BlockType.Jukebox:
            case BlockType.MobSpawner:
            case BlockType.Sign:
            case BlockType.WallSign:
            case BlockType.NetherPortal:
            case BlockType.Bed:
            case BlockType.WoodDoor:
            case BlockType.IronDoor:
                return true;

            case BlockType.Piston:
            case BlockType.StickyPiston:
                return BlockPiston.IsExtended(world.GetMetadata(x, y, z));
        }

        return !BlockRegistry.Get(t).IsBreakable;
    }

    public static bool InBounds(Vector3i p) => p.Y >= 0 && p.Y < Terrain.Chunk.HEIGHT;

    public static List<Vector3i>? CollectPush(World world, Vector3i piston, int facing, out Vector3i freeCell)
    {
        var line = new List<Vector3i>();
        var cur = Facing6.Offset(piston, facing);
        freeCell = cur;

        for (int i = 0; i <= MAX_PUSH; i++)
        {
            if (!InBounds(cur))
                return null;

            var t = world.GetBlock(cur.X, cur.Y, cur.Z);

            if (IsCrushable(t))
            {
                freeCell = cur;
                return line;
            }

            if (IsImmovable(world, cur.X, cur.Y, cur.Z, t))
                return null;

            if (line.Count == MAX_PUSH)
                return null;
            
            line.Add(cur);
            cur = Facing6.Offset(cur, facing);
        }

        return null;
    }
}