using DCI.Core;

namespace DCI.Terrain.Blocks;

/// <summary>Flowing fluid: metadata is a level (0 source to 7 thinnest, bit 3 falling); the block is shared, so flow state stays in locals</summary>
public abstract class BlockFluid : Block
{
    public override MeshShape MeshShape => MeshShape.Fluid;

    protected abstract int DecayPerBlock { get; }

    protected virtual int DecayPerBlockIn(World world) => DecayPerBlock;

    protected virtual bool FormsInfiniteSources => false;

    protected const int MAX_LEVEL = 8;

    protected const int FALLING_FLAG = 8;

    public override bool IsSolid => false;
    public override bool IsBreakable => false;
    public override bool IsFluid => true;
    public override bool IsTransparent => true;

    public static float FillFraction(int metadata)
    {
        int level = (metadata & FALLING_FLAG) != 0 ? 0 : metadata & 7;
        return (level + 1) / 9f;
    }

    public static float SurfaceHeight(int metadata) => 1f - FillFraction(metadata);

    public const float FLOW_PUSH_PER_TICK = 0.014f;

    public static Vector3 FlowDirection(World world, int x, int y, int z, BlockType fluid)
    {
        int here = EffectiveLevel(world, x, y, z, fluid);
        if (here < 0)
            return Vector3.Zero;

        var flow = Vector3.Zero;

        for (int dir = 0; dir < 4; dir++)
        {
            var (nx, nz) = Neighbour(x, z, dir);

            int neighbour = EffectiveLevel(world, nx, y, nz, fluid);
            if (neighbour >= 0)
            {
                int drop = neighbour - here;
                flow += new Vector3((nx - x) * drop, 0f, (nz - z) * drop);
                continue;
            }

            if (BlocksFlow(world, nx, y, nz))
                continue;

            int below = EffectiveLevel(world, nx, y - 1, nz, fluid);
            if (below < 0)
                continue;

            int fallDrop = below - (here - MAX_LEVEL);
            flow += new Vector3((nx - x) * fallDrop, 0f, (nz - z) * fallDrop);
        }

        return flow.LengthSquared() > 0.0001f ? Vector3.Normalize(flow) : Vector3.Zero;
    }

    private static int EffectiveLevel(World world, int x, int y, int z, BlockType fluid)
    {
        if (world.GetBlock(x, y, z) != fluid)
            return -1;

        int meta = world.GetMetadata(x, y, z);
        return (meta & FALLING_FLAG) != 0 ? 0 : meta & 7;
    }

    public static bool ContainsPoint(World world, BlockType fluid, Vector3 point)
    {
        int bx = (int)MathF.Floor(point.X);
        int by = (int)MathF.Floor(point.Y);
        int bz = (int)MathF.Floor(point.Z);

        if (world.GetBlock(bx, by, bz) != fluid)
            return false;

        // Fluid above fills the cell to the top; only the topmost cell has a surface gap
        if (world.GetBlock(bx, by + 1, bz) == fluid)
            return true;

        return point.Y < by + SurfaceHeight(world.GetMetadata(bx, by, bz));
    }

    protected virtual void OnMeetOpposingFluid(World world, int x, int y, int z) { }

    protected virtual void OnWashAway(World world, int x, int y, int z, BlockType washedAway) { }

    protected virtual BlockType OpposingFluid => BlockType.Air;

    /// <summary>One flow step: settle this cell's level, then try to fall, then spread sideways only if it couldn't fall.</summary>
    public override void ScheduledTick(World world, int x, int y, int z, Random random)
    {
        int level = world.GetMetadata(x, y, z);

        // Step 1: settle this cell's level against its neighbours; sources skip this
        if (level > 0)
        {
            int adjacentSources = 0;
            int smallest = -100;
            smallest = SmallestNeighbourLevel(world, x - 1, y, z, smallest, ref adjacentSources);
            smallest = SmallestNeighbourLevel(world, x + 1, y, z, smallest, ref adjacentSources);
            smallest = SmallestNeighbourLevel(world, x, y, z - 1, smallest, ref adjacentSources);
            smallest = SmallestNeighbourLevel(world, x, y, z + 1, smallest, ref adjacentSources);

            int settled = smallest + DecayPerBlockIn(world);
            if (settled >= MAX_LEVEL || smallest < 0)
                settled = -1;

            // Fed from above: take the falling flag so a falling column stays full
            int above = LevelAt(world, x, y + 1, z);
            if (above >= 0)
                settled = above >= MAX_LEVEL ? above : above + FALLING_FLAG;

            // Two neighbouring sources over solid ground make a third (water only), allowing infinite pools
            if (FormsInfiniteSources && adjacentSources >= 2)
            {
                var below = world.GetBlock(x, y - 1, z);
                if (BlockRegistry.IsSolid(below) || (below == Type && world.GetMetadata(x, y - 1, z) == 0))
                    settled = 0;
            }

            if (settled != level)
            {
                if (settled < 0)
                {
                    world.SetBlock(x, y, z, BlockType.Air);
                    // Clear the level, since metadata also stores facings for whatever is built here next
                    world.SetMetadata(x, y, z, 0);
                    return;
                }

                level = settled;
                world.SetMetadata(x, y, z, (byte)settled);
                ScheduleAround(world, x, y, z);
            }
        }

        // Step 2: fall
        if (CanDisplace(world, x, y - 1, z))
        {
            if (world.GetBlock(x, y - 1, z) == OpposingFluid)
            {
                OnMeetOpposingFluid(world, x, y - 1, z);
                return;
            }

            // The cell below carries the falling flag, or this cell's level if it's already falling
            FlowInto(world, x, y - 1, z, level >= MAX_LEVEL ? level : level | FALLING_FLAG);
            return;
        }

        // Step 3: spread sideways, only from a source or a cell resting on solid ground, so waterfalls stay columns
        if (level < 0 || (level != 0 && !BlocksFlow(world, x, y - 1, z)))
            return;

        // A falling cell spreads as if one step from a source, so a waterfall's pool fills properly
        int decay = DecayPerBlockIn(world);
        int spreadLevel = level >= MAX_LEVEL ? decay : level + decay;
        if (spreadLevel >= MAX_LEVEL)
            return;

        var directions = OptimalFlowDirections(world, x, y, z);

        if (directions[0])
        {
            TrySpread(world, x - 1, y, z, spreadLevel);
        }
        if (directions[1])
        {
            TrySpread(world, x + 1, y, z, spreadLevel);
        }
        if (directions[2])
        {
            TrySpread(world, x, y, z - 1, spreadLevel);
        }
        if (directions[3])
        {
            TrySpread(world, x, y, z + 1, spreadLevel);
        }
    }

    /// <summary>A chunk read from a save has lost its pending fluid updates, so fluid that may still have somewhere to go is ticked again once it simulates.
    /// Flowing cells, and any fluid with open space below or beside it inside the chunk; the chunk's edges are woken when each neighbour arrives.</summary>
    internal static void WakeUnsettled(Chunk chunk)
    {
        int baseX = chunk.ChunkX * Chunk.WIDTH, baseZ = chunk.ChunkZ * Chunk.DEPTH;
        for (int x = 0; x < Chunk.WIDTH; x++)
        {
            for (int z = 0; z < Chunk.DEPTH; z++)
            {
                for (int y = 1; y < Chunk.HEIGHT; y++)
                {
                    if (!BlockRegistry.IsFluid(chunk.GetBlock(x, y, z)))
                        continue;

                    bool wake = chunk.GetMetadata(x, y, z) != 0
                                || IsOpen(chunk, x, y - 1, z)
                                || IsOpen(chunk, x - 1, y, z) || IsOpen(chunk, x + 1, y, z)
                                || IsOpen(chunk, x, y, z - 1) || IsOpen(chunk, x, y, z + 1);
                    if (wake)
                    {
                        (chunk.PendingBlockTicks ??= new()).Add(new Vector3i(baseX + x, y, baseZ + z));
                    }
                }
            }
        }
    }

    private static bool IsOpen(Chunk chunk, int x, int y, int z)
    {
        if (x is < 0 or >= Chunk.WIDTH || z is < 0 or >= Chunk.DEPTH || y < 0)
            return false;

        var b = chunk.GetBlock(x, y, z);
        return !BlockRegistry.IsSolid(b) && !BlockRegistry.IsFluid(b);
    }

    private int LevelAt(World world, int x, int y, int z)
        => world.GetBlock(x, y, z) == Type ? world.GetMetadata(x, y, z) : -1;

    private int SmallestNeighbourLevel(World world, int x, int y, int z, int current, ref int adjacentSources)
    {
        int level = LevelAt(world, x, y, z);
        if (level < 0)
            return current;

        if (level == 0)
            adjacentSources++;

        if (level >= MAX_LEVEL)
            level = 0;

        return current >= 0 && level >= current ? current : level;
    }

    private static bool BlocksFlow(World world, int x, int y, int z)
    {
        var block = world.GetBlock(x, y, z);
        return block != BlockType.Air && (BlockRegistry.IsSolid(block) || block == BlockType.NetherPortal);
    }

    private bool CanDisplace(World world, int x, int y, int z)
    {
        var block = world.GetBlock(x, y, z);

        if (block == Type)
            return false;

        if (IsNearSponge(world, x, y, z))
            return false;

        // The opposing fluid is reacted with, not displaced, so the reaction gets to run
        if (block == OpposingFluid)
            return true;

        return !BlocksFlow(world, x, y, z);
    }

    /// <summary>Marks the chunk it changes for saving, springs included, or a reloaded chunk would start its flow over from the source</summary>
    private void FlowInto(World world, int x, int y, int z, int level)
    {
        if (!CanDisplace(world, x, y, z))
            return;

        var existing = world.GetBlock(x, y, z);
        world.SetChunkAsModified(x, y, z);

        if (existing == OpposingFluid)
        {
            OnMeetOpposingFluid(world, x, y, z);
            return;
        }

        if (existing != BlockType.Air)
        {
            GameContext.Current?.ParticleSystem?.SpawnBlockBreakParticles(new Vector3(x, y, z), existing);
            OnWashAway(world, x, y, z, existing);
        }

        world.SetBlock(x, y, z, Type);
        world.SetMetadata(x, y, z, (byte)level);
        ScheduleAround(world, x, y, z);
    }

    private void TrySpread(World world, int x, int y, int z, int level)
    {
        int existing = LevelAt(world, x, y, z);
        if (existing >= 0)
        {
            if (existing >= MAX_LEVEL || (existing & 7) <= level)
                return;

            world.SetMetadata(x, y, z, (byte)level);
            world.SetChunkAsModified(x, y, z);
            ScheduleAround(world, x, y, z);
            return;
        }

        FlowInto(world, x, y, z, level);
    }

    private bool[] OptimalFlowDirections(World world, int x, int y, int z)
    {
        Span<int> cost = stackalloc int[4];

        for (int dir = 0; dir < 4; dir++)
        {
            cost[dir] = 1000;

            var (nx, nz) = Neighbour(x, z, dir);

            if (BlocksFlow(world, nx, y, nz) || (world.GetBlock(nx, y, nz) == Type && world.GetMetadata(nx, y, nz) == 0))
                continue;

            cost[dir] = BlocksFlow(world, nx, y - 1, nz) ? FlowCost(world, nx, y, nz, 1, dir) : 0;
        }

        int best = cost[0];
        for (int i = 1; i < 4; i++)
        {
            if (cost[i] < best)
                best = cost[i];
        }

        var optimal = new bool[4];
        for (int i = 0; i < 4; i++)
        {
            optimal[i] = cost[i] == best;
        }

        return optimal;
    }

    private int FlowCost(World world, int x, int y, int z, int distance, int cameFrom)
    {
        int best = 1000;

        for (int dir = 0; dir < 4; dir++)
        {
            if (IsOpposite(dir, cameFrom))
                continue;

            var (nx, nz) = Neighbour(x, z, dir);

            if (BlocksFlow(world, nx, y, nz) || (world.GetBlock(nx, y, nz) == Type && world.GetMetadata(nx, y, nz) == 0))
                continue;

            if (!BlocksFlow(world, nx, y - 1, nz))
                return distance;

            if (distance >= 4)
                continue;

            int cost = FlowCost(world, nx, y, nz, distance + 1, dir);
            if (cost < best)
                best = cost;
        }

        return best;
    }

    /// <summary>Direction indices: 0 negative X, 1 positive X, 2 negative Z, 3 positive Z</summary>
    private static (int x, int z) Neighbour(int x, int z, int dir) => dir switch
    {
        0 => (x - 1, z),
        1 => (x + 1, z),
        2 => (x, z - 1),
        _ => (x, z + 1),
    };

    private static bool IsOpposite(int a, int b) => (a ^ 1) == b;

    private static void ScheduleAround(World world, int x, int y, int z)
    {
        world.ScheduleBlockTick(x, y, z);
        world.ScheduleBlockTick(x - 1, y, z);
        world.ScheduleBlockTick(x + 1, y, z);
        world.ScheduleBlockTick(x, y - 1, z);
        world.ScheduleBlockTick(x, y + 1, z);
        world.ScheduleBlockTick(x, y, z - 1);
        world.ScheduleBlockTick(x, y, z + 1);
    }

    protected static bool IsNearSponge(World world, int x, int y, int z)
    {
        int r = BlockSponge.ABSORB_RADIUS;

        if (!AnySpongeInChunksAround(world, x, z, r))
            return false;

        for (int dx = -r; dx <= r; dx++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    if (world.GetBlock(x + dx, y + dy, z + dz) == BlockType.Sponge)
                        return true;
                }
            }
        }

        return false;
    }

    /// <summary>The radius is under a chunk, so it spans at most 2x2 chunks: those holding its min and max corners</summary>
    private static bool AnySpongeInChunksAround(World world, int x, int z, int radius)
    {
        int minChunkX = (x - radius) >> 4, maxChunkX = (x + radius) >> 4;
        int minChunkZ = (z - radius) >> 4, maxChunkZ = (z + radius) >> 4;

        for (int cx = minChunkX; cx <= maxChunkX; cx++)
        {
            for (int cz = minChunkZ; cz <= maxChunkZ; cz++)
            {
                // A chunk that isn't resident can't be holding a sponge that matters here: fluid only flows inside loaded chunks anyway
                if (world.GetChunk(cx, cz) is { SpongeCount: > 0 })
                    return true;
            }
        }

        return false;
    }
}
