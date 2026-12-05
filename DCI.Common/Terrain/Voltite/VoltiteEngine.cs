using DCI.Terrain.Blocks;
using DCI.Terrain.Blocks.Voltite;

namespace DCI.Terrain.Voltite;

public static class VoltiteEngine
{
    public const int MAX_POWER = 15;

    public static int GetEmittedPower(World world, int x, int y, int z, Direction toward)
    {
        var block = world.GetBlock(x, y, z);
        int meta = world.GetMetadata(x, y, z);

        return block switch
        {
            BlockType.VoltiteWire => meta,
            BlockType.Lever => BlockLever.IsOn(meta) ? MAX_POWER : 0,
            BlockType.StoneButton => BlockButton.IsOn(meta) ? MAX_POWER : 0,
            BlockType.StonePlate or BlockType.WoodPlate => BlockPressurePlate.IsOn(meta) ? MAX_POWER : 0,
            BlockType.VoltiteTorchLit or BlockType.VoltiteTorchOff => BlockVoltiteTorch.GetEmittedPower(world, x, y, z, toward),
            BlockType.VoltiteRepeaterOn or BlockType.VoltiteRepeaterOff => world.GetBlock(x, y, z) == BlockType.VoltiteRepeaterOn && BlockVoltiteRepeater.FrontOffset(BlockVoltiteRepeater.Facing(meta)) == DirToOffset(toward) ? MAX_POWER : 0,
            _ => 0,
        };
    }

    private static (int dx, int dz) DirToOffset(Direction d) => d switch
    {
        Direction.North => (0, -1),
        Direction.South => (0, 1),
        Direction.East => (1, 0),
        Direction.West => (-1, 0),
        _ => (0, 0)
    };

    public static void NotifyNeighbors(World world, int x, int y, int z) =>
        NotifyNeighbors(world, x, y, z, world.GetMetadata(x, y, z));

    public static void NotifyNeighbors(World world, int x, int y, int z, int meta)
    {
        WakeNeighbors(world, x, y, z);

        // Also wakes the support block's neighbours, so a torch on another face of it (a NOT gate) reacts
        var support = Directions.Offset(new Vector3i(x, y, z), BlockLever.Face(meta));
        WakeNeighbors(world, support.X, support.Y, support.Z);
    }

    private static void WakeNeighbors(World world, int x, int y, int z)
    {
        (int dx, int dy, int dz)[] neighbors =
            [(0, 1, 0), (0, -1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1)];

        foreach (var (dx, dy, dz) in neighbors)
        {
            int nx = x + dx, ny = y + dy, nz = z + dz;
            if (world.GetBlock(nx, ny, nz) == BlockType.VoltiteWire)
            {
                UpdateNetwork(world, nx, ny, nz);
            }
            else
            {
                world.ScheduleBlockTick(nx, ny, nz);
            }
            
            var below = world.GetBlock(nx, ny - 1, nz);
            if (below is BlockType.Piston or BlockType.StickyPiston)
            {
                world.ScheduleBlockTick(nx, ny - 1, nz);
            }

            // Power passes through solid blocks, so wake whatever is on the far side too
            if (IsConductor(world, nx, ny, nz))
            {
                WakeAround(world, nx, ny, nz, updateWire: true);
            }
        }
    }

    /// <summary>updateWire is false from UpdateNetwork itself, which would otherwise recurse</summary>
    private static void WakeAround(World world, int x, int y, int z, bool updateWire)
    {
        foreach (var dir in Directions.All)
        {
            var n = Directions.Offset(new Vector3i(x, y, z), dir);
            if (world.GetBlock(n.X, n.Y, n.Z) != BlockType.VoltiteWire)
            {
                world.ScheduleBlockTick(n.X, n.Y, n.Z);
            }
            else if (updateWire)
            {
                UpdateNetwork(world, n.X, n.Y, n.Z);
            }
        }
    }

    public static bool IsIndirectlyPowered(World world, int x, int y, int z)
    {
        var here = new Vector3i(x, y, z);
        foreach (var dir in Directions.All)
        {
            var n = Directions.Offset(here, dir);
            if (GetEmittedPower(world, n.X, n.Y, n.Z, Directions.Opposite(dir)) > 0 || IsStronglyPowered(world, n))
                return true;
        }

        return false;
    }

    public static bool IsConductor(World world, int x, int y, int z)
    {
        var type = world.GetBlock(x, y, z);
        return BlockRegistry.IsSolid(type) && !BlockRegistry.IsTransparent(type);
    }

    /// <summary>True if a neighbouring source powers this block directly; ignoreWire lets wire avoid powering itself back.</summary>
    public static bool IsStronglyPowered(World world, Vector3i pos, bool ignoreWire = false)
    {
        if (!IsConductor(world, pos.X, pos.Y, pos.Z))
            return false;

        foreach (var dir in Directions.All)
        {
            var n = Directions.Offset(pos, dir);
            if (ignoreWire && world.GetBlock(n.X, n.Y, n.Z) == BlockType.VoltiteWire)
                continue;

            if (PowersInto(world, n, Directions.Opposite(dir)))
                return true;
        }

        return false;
    }

    private static bool PowersInto(World world, Vector3i src, Direction toward)
    {
        var block = world.GetBlock(src.X, src.Y, src.Z);
        int meta = world.GetMetadata(src.X, src.Y, src.Z);

        return block switch
        {
            BlockType.VoltiteTorchLit => toward == Direction.Up && BlockVoltiteTorch.Attachment(meta) != Direction.Up,
            BlockType.Lever => BlockLever.IsOn(meta) && toward == BlockLever.Face(meta),
            BlockType.StoneButton => BlockButton.IsOn(meta) && toward == BlockLever.Face(meta),
            BlockType.StonePlate or BlockType.WoodPlate => BlockPressurePlate.IsOn(meta) && toward == Direction.Down,
            BlockType.VoltiteRepeaterOn => GetEmittedPower(world, src.X, src.Y, src.Z, toward) > 0,
            BlockType.VoltiteWire => meta > 0 && (toward == Direction.Down || WirePointsInto(world, src, toward)),
            _ => false,
        };
    }

    private static bool WirePointsInto(World world, Vector3i wire, Direction toward)
    {
        if (toward is Direction.Up or Direction.Down)
            return false;

        int mask = WireConnectionMask(world, wire.X, wire.Y, wire.Z, out _);
        if (mask == 0)
            return true;

        bool Connects(Direction d) => (mask & (1 << Array.IndexOf(Directions.Horizontal, d))) != 0;

        bool alongZ = toward is Direction.North or Direction.South;
        bool turnsOff = alongZ ? Connects(Direction.East) || Connects(Direction.West)
                               : Connects(Direction.North) || Connects(Direction.South);

        return !turnsOff && Connects(Directions.Opposite(toward));
    }

    public static bool IsPositionPowered(World world, int x, int y, int z)
    {
        var here = new Vector3i(x, y, z);
        foreach (var dir in Directions.All)
        {
            var n = Directions.Offset(here, dir);
            int fed = GetEmittedPower(world, n.X, n.Y, n.Z, Directions.Opposite(dir));
            if (fed > 0)
                return true;
        }

        return false;
    }

    /// <summary>Recomputes a whole connected wire network in one pass, so cutting a source drops it to 0 at once</summary>
    public static void UpdateNetwork(World world, int startX, int startY, int startZ)
    {
        var visited = new HashSet<(int x, int y, int z)>();
        var stack = new Stack<(int x, int y, int z)>();
        stack.Push((startX, startY, startZ));
        visited.Add((startX, startY, startZ));

        while (stack.Count > 0)
        {
            var (cx, cy, cz) = stack.Pop();
            foreach (var dir in Directions.All)
            {
                var n = Directions.Offset(new Vector3i(cx, cy, cz), dir);
                var key = (n.X, n.Y, n.Z);
                if (!visited.Contains(key) && world.GetBlock(n.X, n.Y, n.Z) == BlockType.VoltiteWire)
                {
                    visited.Add(key);
                    stack.Push(key);
                }
            }

            // Same dip and climb steps WireConnectionMask draws, so wire that looks connected also conducts
            foreach (var dir in Directions.Horizontal)
            {
                var step = StepWireNeighbor(world, cx, cy, cz, dir);
                if (!step.HasValue) continue;

                var key = (step.Value.pos.X, step.Value.pos.Y, step.Value.pos.Z);
                if (!visited.Contains(key))
                {
                    visited.Add(key);
                    stack.Push(key);
                }
            }
        }

        var levels = new Dictionary<(int x, int y, int z), int>();
        foreach (var key in visited)
        {
            levels[key] = 0;
        }

        var fedByBlock = new HashSet<(int x, int y, int z)>();
        foreach (var key in visited)
        {
            var here = new Vector3i(key.x, key.y, key.z);
            foreach (var dir in Directions.All)
            {
                if (IsStronglyPowered(world, Directions.Offset(here, dir), ignoreWire: true))
                {
                    fedByBlock.Add(key);
                    break;
                }
            }
        }

        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (var key in visited)
            {
                var (cx, cy, cz) = key;
                int best = fedByBlock.Contains(key) ? MAX_POWER : 0;

                foreach (var dir in Directions.Horizontal)
                {
                    var n = Directions.Offset(new Vector3i(cx, cy, cz), dir);
                    var nKey = (n.X, n.Y, n.Z);

                    // Neighbours still being recomputed are read from levels, since the world still holds their old value
                    if (levels.TryGetValue(nKey, out int neighborLevel))
                    {
                        if (neighborLevel > best)
                            best = neighborLevel;
                    }
                    else
                    {
                        int fed = GetEmittedPower(world, n.X, n.Y, n.Z, Directions.Opposite(dir));
                        if (fed > best)
                            best = fed;
                    }

                    var step = StepWireNeighbor(world, cx, cy, cz, dir);
                    if (step.HasValue &&
                        levels.TryGetValue((step.Value.pos.X, step.Value.pos.Y, step.Value.pos.Z), out int stepLevel) &&
                        stepLevel > best)
                        best = stepLevel;
                }

                // Wire directly above/below also feeds this one (dust climbing a raised block)
                if (levels.TryGetValue((cx, cy + 1, cz), out int aboveLevel) && aboveLevel > best)
                    best = aboveLevel;

                if (levels.TryGetValue((cx, cy - 1, cz), out int belowWireLevel))
                {
                    if (belowWireLevel > best)
                        best = belowWireLevel;
                }
                else
                {
                    int below = GetEmittedPower(world, cx, cy - 1, cz, Direction.Up);
                    if (below > best)
                        best = below;
                }

                int newLevel = Math.Max(0, best - 1);
                if (newLevel != levels[key])
                {
                    levels[key] = newLevel;
                    changed = true;
                }
            }
        }

        foreach (var key in visited)
        {
            var (cx, cy, cz) = key;
            int newLevel = levels[key];
            if (newLevel != world.GetMetadata(cx, cy, cz))
            {
                world.SetMetadata(cx, cy, cz, (byte)newLevel);
                world.SetChunkAsModified(cx, cy, cz);
            }
        }

        foreach (var key in visited)
        {
            var (cx, cy, cz) = key;
            foreach (var dir in Directions.Horizontal)
            {
                var n = Directions.Offset(new Vector3i(cx, cy, cz), dir);
                if (world.GetBlock(n.X, n.Y, n.Z) != BlockType.VoltiteWire)
                {
                    world.ScheduleBlockTick(n.X, n.Y, n.Z);
                }

                if (IsConductor(world, n.X, n.Y, n.Z))
                {
                    WakeAround(world, n.X, n.Y, n.Z, updateWire: false);
                }
            }

            if (IsConductor(world, cx, cy - 1, cz))
            {
                WakeAround(world, cx, cy - 1, cz, updateWire: false);
            }
        }
    }

    /// <summary>climbMask flags which connections climb a block (rather than flat or dipping), for the renderer</summary>
    public static int WireConnectionMask(World world, int x, int y, int z, out int climbMask)
    {
        int mask = 0;
        climbMask = 0;
        var here = new Vector3i(x, y, z);

        for (int i = 0; i < 4; i++)
        {
            var dir = Directions.Horizontal[i];
            var n = Directions.Offset(here, dir);
            var block = world.GetBlock(n.X, n.Y, n.Z);

            if (block == BlockType.VoltiteWire || block == BlockType.Lever || block == BlockType.StoneButton || block == BlockType.StonePlate || block == BlockType.WoodPlate || block == BlockType.DetectorRail)
            {
                mask |= 1 << i;
                continue;
            }

            if (block == BlockType.VoltiteRepeaterOn || block == BlockType.VoltiteRepeaterOff)
            {
                int facing = BlockVoltiteRepeater.Facing(world.GetMetadata(n.X, n.Y, n.Z));
                var offset = DirToOffset(dir);
                if (offset == BlockVoltiteRepeater.FrontOffset(facing) || offset == BlockVoltiteRepeater.BackOffset(facing))
                    mask |= 1 << i;
                continue;
            }

            var step = StepWireNeighbor(world, x, y, z, dir);
            if (step.HasValue)
            {
                mask |= 1 << i;
                if (step.Value.isClimb)
                    climbMask |= 1 << i;
            }
        }

        return mask;
    }

    private static (Vector3i pos, bool isClimb)? StepWireNeighbor(World world, int x, int y, int z, Direction dir)
    {
        var n = Directions.Offset(new Vector3i(x, y, z), dir);
        var block = world.GetBlock(n.X, n.Y, n.Z);

        if (!BlockRegistry.IsSolid(block))
        {
            var down = new Vector3i(n.X, n.Y - 1, n.Z);
            return world.GetBlock(down.X, down.Y, down.Z) == BlockType.VoltiteWire ? (down, false) : null;
        }

        var up = new Vector3i(n.X, n.Y + 1, n.Z);
        if (world.GetBlock(up.X, up.Y, up.Z) == BlockType.VoltiteWire &&
            !BlockRegistry.IsSolid(world.GetBlock(x, y + 1, z)))
            return (up, true);

        return null;
    }
}