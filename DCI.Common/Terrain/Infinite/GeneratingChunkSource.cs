using DCI.Terrain.Blocks;
using System.Collections.Concurrent;
using DCI.Saving;

namespace DCI.Terrain.Infinite;

public sealed class GeneratingChunkSource : IChunkSource
{
    private readonly World mWorld;
    private readonly IChunkGenerator mGenerator;
    private readonly string mSaveDir;
    private readonly ConcurrentDictionary<ChunkCoord, byte> mInFlight = new();
    private readonly ConcurrentQueue<Chunk> mCompleted = new();

    public GeneratingChunkSource(World world, IChunkGenerator generator, string saveDir)
    {
        mWorld = world;
        mGenerator = generator;
        mSaveDir = saveDir;
    }

    public string? SaveDirectory => mSaveDir;

    public void RequestChunk(ChunkCoord coord)
    {
        if(!mInFlight.TryAdd(coord, 0))
            return;

        Task.Run(() =>
        {
            try
            {
                // Worker thread: touches only this chunk's own array plus pure noise, no world/GL/shared state
                var chunk = new Chunk(coord.X, coord.Z, mWorld);
                bool loaded;
                try
                {
                    loaded = ChunkBlob.TryLoadFromDisk(chunk, mSaveDir);
                }
                catch (Exception loadEx)
                {
                    Console.WriteLine($"[ChunkSource] Save file for {coord} failed to load, regenerating: {loadEx.Message}");
                    loaded = false;
                }

                if (!loaded)
                {
                    mGenerator.Generate(chunk, coord.X, coord.Z);
                }
                else
                {
                    chunk.MarkLoadedFromSave();
                    BlockFluid.WakeUnsettled(chunk);
                    mGenerator.BuildBiomeCaches(chunk, coord.X, coord.Z);
                }

                // Lighting is done here so integration doesn't hitch the main thread
                mWorld.SeedChunkLightingOffThread(chunk);

                mCompleted.Enqueue(chunk);
            }
            catch (Exception ex)
            {
                // Nothing awaits this Task, so an uncaught exception would vanish silently, leaving a hole in the world
                Console.WriteLine($"[ChunkSource] Generating {coord} failed: {ex}");
            }
            finally
            {
                // Cleared once queued; a duplicate request in between only wastes one generation
                mInFlight.TryRemove(coord, out _);
            }
        });
    }

    public bool TryDequeueCompleted(out Chunk chunk) => mCompleted.TryDequeue(out chunk!);
}