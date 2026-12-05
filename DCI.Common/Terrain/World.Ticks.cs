using DCI.Core;
using DCI.Rendering;
using DCI.Terrain.Blocks;

namespace DCI.Terrain;

public partial class World
{
    private const int RANDOM_DISPLAY_RADIUS = 16;
    private const int RANDOM_DISPLAY_ITERATIONS = 1000;
    private const int RANDOM_TICKS_PER_CHUNK = 24;
    private const int MAX_BLOCK_TICKS_PER_TICK = 256;
    
    private const int VOID_PARTICLE_Y = 8;
    private static readonly Vector3 VoidMoteColor = new(0.45f, 0.45f, 0.5f);
    
    public long Ticks { get; private set; }

    private int mCaveSoundCountdown = -1;

    public void RandomDisplayUpdates(Vector3 playerPos)
    {
        int px = (int)playerPos.X;
        int py = (int)playerPos.Y;
        int pz = (int)playerPos.Z;

        for (int i = 0; i < RANDOM_DISPLAY_ITERATIONS; i++)
        {
            // Triangular spread: blocks near the player get picked far more often
            int x = px + mWorldRand.Next(RANDOM_DISPLAY_RADIUS) - mWorldRand.Next(RANDOM_DISPLAY_RADIUS);
            int y = py + mWorldRand.Next(RANDOM_DISPLAY_RADIUS) - mWorldRand.Next(RANDOM_DISPLAY_RADIUS);
            int z = pz + mWorldRand.Next(RANDOM_DISPLAY_RADIUS) - mWorldRand.Next(RANDOM_DISPLAY_RADIUS);

            var blockType = GetBlock(x, y, z);
            if (blockType != BlockType.Air)
            {
                BlockRegistry.Get(blockType).RandomDisplayTick(this, x, y, z, mWorldRand);
            }
            else if (y < VOID_PARTICLE_Y && mWorldRand.Next(VOID_PARTICLE_Y) > y && !Settings.IsNether &&
                     GameContext.Current?.IsCreative == false)
            {
                GameContext.Current.ParticleSystem?.SpawnVoltiteDustParticle(
                    new Vector3(x + mWorldRand.NextSingle(), y + mWorldRand.NextSingle(), z + mWorldRand.NextSingle()),
                    VoidMoteColor);
            }
        }
    }

    /// <summary>Skips positions already queued, since SetBlock schedules the block and all its neighbours</summary>
    public void ScheduleBlockTick(int x, int y, int z)
    {
        // A connected client never drains this queue; the server simulates and sends results
        if (ServerDrivenBlockTicks)
            return;

        var blockType = GetBlock(x, y, z);
        int tickRate = BlockRegistry.GetTickRate(blockType);
        if (tickRate <= 0)
            return;

        var key = (x, y, z);
        if (mScheduledTickSet.Contains(key))
            return;

        mScheduledTickSet.Add(key);
        mBlockTickQueue.Enqueue((x, y, z, tickRate));
    }

    private void ScheduleNeighborTicks(int x, int y, int z)
    {
        ScheduleBlockTick(x, y + 1, z);
        ScheduleBlockTick(x, y - 1, z);
        ScheduleBlockTick(x + 1, y, z);
        ScheduleBlockTick(x - 1, y, z);
        ScheduleBlockTick(x, y, z + 1);
        ScheduleBlockTick(x, y, z - 1);
    }

    /// <summary>Processes only the queue's starting size per call, so requeued entries wait for the next tick</summary>
    public void DoScheduledTick()
    {
        Ticks++;
        int count = Math.Min(mBlockTickQueue.Count, MAX_BLOCK_TICKS_PER_TICK);
        for (int i = 0; i < count; i++)
        {
            var (x, y, z, countdown) = mBlockTickQueue.Dequeue();

            if (countdown > 0)
            {
                mBlockTickQueue.Enqueue((x, y, z, countdown - 1));
                continue;
            }

            mScheduledTickSet.Remove((x, y, z));

            var chunk = GetChunk(x >> 4, z >> 4);
            if (chunk == null)
                continue;
            // Out of simulation range: park it so it resumes when the chunk comes back into range
            if (!chunk.IsLoaded)
            {
                (chunk.PendingBlockTicks ??= new()).Add(new Vector3i(x, y, z));
                continue;
            }

            var blockType = GetBlock(x, y, z);
            var blockDef = BlockRegistry.Get(blockType);
            if (blockDef.TickRate > 0)
            {
                blockDef.ScheduledTick(this, x, y, z, mWorldRand);
            }
        }
    }

    public void DoRandomTick()
    {
        // Server owns this simulation; a client growing its own trees would desync from replicated changes
        if (ServerDrivenBlockTicks)
            return;

        foreach (var chunk in LoadedChunks)
        {
            if (!chunk.IsLoaded)
                continue;

            for (int i = 0; i < RANDOM_TICKS_PER_CHUNK; i++)
            {
                // LCG step: cheap repeatable scatter
                mRandomTickSeed = mRandomTickSeed * 1664525 + 1013904223;

                // Different bit ranges per axis avoid correlation; masks work since dims are powers of two
                int rX = (mRandomTickSeed >> 4) & (Chunk.WIDTH - 1);
                int rZ = (mRandomTickSeed >> 8) & (Chunk.DEPTH - 1);
                int rY = (mRandomTickSeed >> 12) & (Chunk.HEIGHT - 1);

                BlockType blockType = chunk.GetBlock(rX, rY, rZ);

                if (blockType == BlockType.Air || !BlockRegistry.TicksRandomly(blockType))
                    continue;

                int worldX = chunk.ChunkX * Chunk.WIDTH + rX;
                int worldZ = chunk.ChunkZ * Chunk.DEPTH + rZ;
                BlockRegistry.Get(blockType).RandomTick(this, worldX, rY, worldZ, mWorldRand);
            }
        }
    }

    public void TickCaveSound(Vector3 playerPos)
    {
        if (mCaveSoundCountdown < 0)
            mCaveSoundCountdown = mWorldRand.Next(12000) + 6000;
        if(mCaveSoundCountdown > 0 && --mCaveSoundCountdown > 0)
            return;

        int x = (int)MathF.Floor(playerPos.X) + mWorldRand.Next(-16, 17);
        int y = (int)MathF.Floor(playerPos.Y) + mWorldRand.Next(-16, 17);
        int z = (int)MathF.Floor(playerPos.Z) + mWorldRand.Next(-16, 17);
        if(GetBlock(x, y, z) != BlockType.Air || GetSkyLight(x, y, z) > 0 || GetBlockLight(x, y, z) > mWorldRand.Next(8))
            return;

        var at = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f);
        if(Vector3.DistanceSquared(at, playerPos) <= 4f)
            return;

        GameContext.Current?.PlayCaveSound(at);
        mCaveSoundCountdown = mWorldRand.Next(12000) + 6000;
    }
}
