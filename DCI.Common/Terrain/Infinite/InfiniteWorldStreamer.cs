using DCI.Saving;
using DCI.Terrain.Blocks;

namespace DCI.Terrain.Infinite;

public sealed class InfiniteWorldStreamer : IDisposable
{
    private const int UNLOAD_SLACK = 3;
    private const int MAX_REQUESTS_PER_UPDATE = 4;
    private const int MAX_INTEGRATIONS_PER_UPDATE = 4;
    private const int MAX_UNLOADS_PER_UPDATE = 4;
    private const int SIMULATION_DISTANCE = 6;

    private readonly World mWorld;
    private readonly IChunkSource mSource;
    private readonly Dictionary<ChunkCoord, Chunk> mChunks = new();

    public InfiniteWorldStreamer(World world, IChunkSource source)
    {
        mWorld = world;
        mSource = source;
    }

    public Action<ChunkCoord>? ChunkIntegrated;

    public IReadOnlyCollection<Chunk> LoadedChunks => mChunks.Values;

    public int LoadedCount => mChunks.Count;

    public Chunk? GetChunk(int cx, int cz) => mChunks.TryGetValue(new ChunkCoord(cx, cz), out var c) ? c : null;

    public void Update(IReadOnlyList<ChunkObserver> observers)
    {
        IntegrateReady(observers);
        RequestMissing(observers);
        UnloadUnwanted(observers);
        UpdateSimulationFlags(observers);
    }

    private void RequestMissing(IReadOnlyList<ChunkObserver> observers)
    {
        int started = 0;

        // Nearest first across all observers, so the world fills in around every player at once
        // Sorting only what's missing: once the area is loaded that's nothing, instead of hundreds of chunks every tick on Far
        mMissing.Clear();
        foreach (var coord in Desired(observers))
        {
            if (!mChunks.ContainsKey(coord))
            {
                mMissing.Add(coord);
            }
        }

        if (mMissing.Count == 0)
            return;

        foreach (var coord in mMissing.OrderBy(c => ChunkMath.NearestObserverDistance(c, observers)))
        {
            if (started >= MAX_REQUESTS_PER_UPDATE)
                break;

            mSource.RequestChunk(coord);
            started++;
        }
    }

    private readonly HashSet<ChunkCoord> mDesired = new();
    private readonly List<ChunkCoord> mMissing = new();

    private HashSet<ChunkCoord> Desired(IReadOnlyList<ChunkObserver> observers)
    {
        var set = mDesired;
        set.Clear();
        foreach (var o in observers)
        {
            foreach (var c in ChunkMath.CircleAround(ChunkMath.ToChunkCoord(o.Position), o.ViewRadius))
            {
                set.Add(c);
            }
        }

        return set;
    }

    /// <summary>Main thread only: GL upload and shared World changes happen here</summary>
    private void IntegrateReady(IReadOnlyList<ChunkObserver> observers)
    {
        int done = 0;
        while (done < MAX_INTEGRATIONS_PER_UPDATE && mSource.TryDequeueCompleted(out var chunk))
        {
            var coord = new ChunkCoord(chunk.ChunkX, chunk.ChunkZ);

            // The player may have walked away while this generated. Drop it
            if (!ChunkMath.WantedByAny(coord, observers, UNLOAD_SLACK))
                continue;

            if (mChunks.ContainsKey(coord))
                continue;

            mChunks[coord] = chunk;

            // Lighting already ran on the worker, so this only seeds the shared light queue
            mWorld.CalculateInitialLightingFor(chunk);

            mWorld.NotifyDirty(chunk);

            // Neighbours were meshed while this chunk was absent, so their border faces are stale
            MarkNeighborDirty(coord.X - 1, coord.Z, chunk);
            MarkNeighborDirty(coord.X + 1, coord.Z, chunk);
            MarkNeighborDirty(coord.X, coord.Z - 1, chunk);
            MarkNeighborDirty(coord.X, coord.Z + 1, chunk);

            ChunkIntegrated?.Invoke(coord);

            done++;
        }
    }

    private void MarkNeighborDirty(int cx, int cz) => MarkNeighborDirty(cx, cz, null);

    private void MarkNeighborDirty(int cx, int cz, Chunk? arrival)
    {
        if (!mChunks.TryGetValue(new ChunkCoord(cx, cz), out var n))
            return;

        n.MarkDirty();

        // Both chunks' edge light was computed while the other didn't exist
        if (arrival != null)
        {
            mWorld.SeedLightAcrossBorder(arrival, n);
            WakeFluidAcrossBorder(arrival, n);
        }
    }

    private void WakeFluidAcrossBorder(Chunk a, Chunk b)
    {
        if (mWorld.ServerDrivenBlockTicks)
            return;

        int dx = b.ChunkX - a.ChunkX, dz = b.ChunkZ - a.ChunkZ;
        for (int i = 0; i < Chunk.WIDTH; i++)
        {
            int ax = dx == 0 ? i : dx > 0 ? Chunk.WIDTH - 1 : 0, az = dz == 0 ? i : dz > 0 ? Chunk.WIDTH - 1 : 0;
            int bx = dx == 0 ? i : dx > 0 ? 0 : Chunk.WIDTH - 1, bz = dz == 0 ? i : dz > 0 ? 0 : Chunk.WIDTH - 1;

            for (int y = 1; y < Chunk.HEIGHT; y++)
            {
                var ta = a.GetBlock(ax, y, az);
                var tb = b.GetBlock(bx, y, bz);
                if (BlockRegistry.IsFluid(ta) && tb == BlockType.Air)
                {
                    mWorld.ScheduleBlockTick(a.ChunkX * Chunk.WIDTH + ax, y, a.ChunkZ * Chunk.WIDTH + az);
                }
                else if (BlockRegistry.IsFluid(tb) && ta == BlockType.Air)
                {
                    mWorld.ScheduleBlockTick(b.ChunkX * Chunk.WIDTH + bx, y, b.ChunkZ * Chunk.WIDTH + bz);
                }
            }
        }
    }

    private void UnloadUnwanted(IReadOnlyList<ChunkObserver> observers)
    {
        int unloaded = 0;
        List<ChunkCoord>? doomed = null;

        foreach (var (coord, _) in mChunks)
        {
            if (unloaded >= MAX_UNLOADS_PER_UPDATE)
                break;

            if (ChunkMath.WantedByAny(coord, observers, UNLOAD_SLACK))
                continue;

            (doomed ??= new()).Add(coord);
            unloaded++;
        }

        if (doomed == null)
            return;

        foreach (var coord in doomed)
        {
            var chunk = mChunks[coord];
            if (mSource.PersistsToDisk && chunk.NeedsSave)
            {
                Serialization.SaveChunk(chunk, mSource.SaveDirectory ?? Serialization.SaveLocation());
            }

            chunk.IsLoaded = false;
            chunk.Dispose();
            mChunks.Remove(coord);
        }
    }

    private void UpdateSimulationFlags(IReadOnlyList<ChunkObserver> observers)
    {
        foreach (var (coord, chunk) in mChunks)
        {
            bool simulate = ChunkMath.NearestObserverDistance(coord, observers) <= SIMULATION_DISTANCE;
            if (simulate && !chunk.IsLoaded && chunk.PendingBlockTicks is { } pending)
            {
                chunk.PendingBlockTicks = null;
                foreach (var p in pending)
                {
                    mWorld.ScheduleBlockTick(p.X, p.Y, p.Z);
                }
            }

            chunk.IsLoaded = simulate;
        }
    }

    public void ForceUnload(ChunkCoord coord)
    {
        if (!mChunks.Remove(coord, out var chunk))
            return;

        chunk.IsLoaded = false;
        chunk.Dispose();
    }
    
    public string? SaveDirectory => mSource.PersistsToDisk ? mSource.SaveDirectory ?? Serialization.SaveLocation() : null;

    public int SaveModified()
    {
        if (!mSource.PersistsToDisk)
            return 0;

        int saved = 0;
        foreach (var c in mChunks.Values)
        {
            if (!c.NeedsSave)
                continue;
            Serialization.SaveChunk(c, mSource.SaveDirectory ?? Serialization.SaveLocation());
            c.NeedsSave = false;
            saved++;
        }

        return saved;
    }

    public void Dispose()
    {
        foreach (var c in mChunks.Values)
        {
            if (mSource.PersistsToDisk && c.NeedsSave)
            {
                Serialization.SaveChunk(c, mSource.SaveDirectory ?? Serialization.SaveLocation());
            }

            // Always dispose, saved or not, so GPU buffers are freed
            c.Dispose();
        }

        mChunks.Clear();
    }
}