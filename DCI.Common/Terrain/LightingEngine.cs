using System.Linq;
using DCI.Core;
using DCI.Terrain.Blocks;

namespace DCI.Terrain;

/// <summary>Flood fill lighting for sky and coloured block light: add and remove queues, drained within a budget.</summary>
public class LightingEngine
{
    /// <summary>Bounds work per tick so a large cascade (e.g. TNT opening a hole to the sky) spreads over several ticks.</summary>
    private const int MAX_UPDATES_PER_TICK = 2048;

    private readonly World mWorld;

    private readonly Queue<LightNode> mSkyLightQueue = new();
    private readonly Queue<LightRemovalNode> mSkyRemovalQueue = new();

    /// <summary>Block light is colored: one add/removal queue pair per channel (0=R, 1=G, 2=B) instead of one</summary>
    private readonly Queue<LightNode>[] mBlockLightQueues = { new(), new(), new() };
    private readonly Queue<LightRemovalNode>[] mBlockRemovalQueues = { new(), new(), new() };

    /// <summary>A voxel waiting to spread its light</summary>
    private struct LightNode
    {
        public int X, Y, Z;

        public LightNode(int x, int y, int z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }

    /// <summary>A voxel whose light was removed, with its old level: dimmer neighbours darken too, brighter ones refill the gap</summary>
    private struct LightRemovalNode
    {
        public int X, Y, Z;
        public byte OldLight;

        public LightRemovalNode(int x, int y, int z, byte oldLight)
        {
            X = x;
            Y = y;
            Z = z;
            OldLight = oldLight;
        }
    }

    private readonly int mMinBlockLight;
    private readonly int mMaxBlockLight;

    private readonly int mMinSunLight;
    private readonly int mMaxSunLight;

    private int ClampBlockLight(int light) => Math.Clamp(light, mMinBlockLight, mMaxBlockLight);
    private int ClampSunLight(int light) => Math.Clamp(light, mMinSunLight, mMaxSunLight);

    /// <summary>Splits emission into 3 channel levels, rounding so a weak channel still spreads past its source</summary>
    private (byte r, byte g, byte b) EmissionColor(Block def, int emission)
    {
        var color = def.LightEmissionColor;
        byte r = (byte)Math.Clamp(MathF.Round(emission * color.X), 0, mMaxBlockLight);
        byte g = (byte)Math.Clamp(MathF.Round(emission * color.Y), 0, mMaxBlockLight);
        byte b = (byte)Math.Clamp(MathF.Round(emission * color.Z), 0, mMaxBlockLight);
        return (r, g, b);
    }

    public LightingEngine(World world)
    {
        mWorld = world;
        var settings = world.Settings;

        mMinBlockLight = settings.MinBlockLightLevel;
        mMaxBlockLight = Math.Min(settings.MaxBlockLightLevel, Chunk.MAX_LIGHT);

        mMinSunLight = settings.MinSunLightLevel;
        mMaxSunLight = Math.Min(settings.MaxSunLightLevel, Chunk.MAX_LIGHT);
    }

    public int PendingSkyLightNodes => mSkyLightQueue.Count;

    public bool HasPendingUpdates =>
        mSkyLightQueue.Count > 0 || mSkyRemovalQueue.Count > 0 ||
        mBlockLightQueues.Any(q => q.Count > 0) || mBlockRemovalQueues.Any(q => q.Count > 0);

    public void CalculateInitialLighting(Chunk chunk)
    {
        // If a generation worker already did this, only the main thread queue seeding remains
        if (chunk.PendingSkyLightSeeds != null)
        {
            CommitPendingEmitters(chunk);
            return;
        }

        SeedInitialLightingOffThread(chunk);
        CommitPendingEmitters(chunk);
    }

    /// <summary>The expensive part of CalculateInitialLighting, touching only the chunk's own arrays so a worker thread can run it</summary>
    public void SeedInitialLightingOffThread(Chunk chunk)
    {
        for (int x = 0; x < Chunk.WIDTH; x++)
        {
            for (int z = 0; z < Chunk.DEPTH; z++)
            {
                int light = Chunk.MAX_LIGHT;
                for (int y = Chunk.HEIGHT - 1; y >= 0; y--)
                {
                    int opacity = BlockRegistry.GetBlockOpacity(chunk.GetBlock(x, y, z));
                    light = Math.Max(0, light - opacity);

                    light = ClampSunLight(light);

                    chunk.SetSkyLightDirect(x, y, z, (byte)light);
                }
            }
        }

        var emitters = new List<Vector3i>();

        for (int x = 0; x < Chunk.WIDTH; x++)
        {
            for (int z = 0; z < Chunk.DEPTH; z++)
            {
                for (int y = 0; y < Chunk.HEIGHT; y++)
                {
                    var block = chunk.GetBlock(x, y, z);
                    if (block == BlockType.Air)
                        continue;

                    var def = BlockRegistry.Get(block);
                    int emission = def.LightEmission;
                    if (emission <= 0)
                        continue;

                    var (r, g, b) = EmissionColor(def, emission);
                    chunk.SetBlockLightDirect(x, y, z, r, g, b);
                    emitters.Add(new Vector3i(x, y, z));
                }
            }
        }

        PropagateBlockLightInChunk(chunk, emitters);
        chunk.PendingSkyLightSeeds = CollectSkyLightFrontier(chunk);
    }

    private void PropagateBlockLightInChunk(Chunk chunk, List<Vector3i> emitters)
    {
        var queue = new Queue<Vector3i>();
        for (int c = 0; c < 3; c++)
        {
            foreach (var e in emitters)
            {
                queue.Enqueue(e);
            }

            while (queue.TryDequeue(out var n))
            {
                int light = GetChannel(chunk, n.X, n.Y, n.Z, c);
                if (light <= 1)
                    continue;

                SpreadInChunk(chunk, queue, c, n.X + 1, n.Y, n.Z, light - 1);
                SpreadInChunk(chunk, queue, c, n.X - 1, n.Y, n.Z, light - 1);
                SpreadInChunk(chunk, queue, c, n.X, n.Y + 1, n.Z, light - 1);
                SpreadInChunk(chunk, queue, c, n.X, n.Y - 1, n.Z, light - 1);
                SpreadInChunk(chunk, queue, c, n.X, n.Y, n.Z + 1, light - 1);
                SpreadInChunk(chunk, queue, c, n.X, n.Y, n.Z - 1, light - 1);
            }
        }
    }

    private void SpreadInChunk(Chunk chunk, Queue<Vector3i> queue, int c, int x, int y, int z, int newLight)
    {
        if (x < 0 || x >= Chunk.WIDTH || y < 0 || y >= Chunk.HEIGHT || z < 0 || z >= Chunk.DEPTH)
            return;

        int light = ClampBlockLight(newLight - BlockRegistry.GetBlockOpacity(chunk.GetBlock(x, y, z)));
        if (light <= GetChannel(chunk, x, y, z, c))
            return;

        chunk.SetBlockLightChannelDirect(x, y, z, c, (byte)light);
        queue.Enqueue(new Vector3i(x, y, z));
    }

    private List<Vector3i> CollectSkyLightFrontier(Chunk chunk)
    {
        var seeds = new List<Vector3i>();

        for (int x = 0; x < Chunk.WIDTH; x++)
        {
            for (int z = 0; z < Chunk.DEPTH; z++)
            {
                for (int y = 0; y < Chunk.HEIGHT; y++)
                {
                    int light = chunk.GetSkyLight(x, y, z);
                    if (light <= 1)
                        continue;

                    if (Spreads(chunk, x - 1, y, z, light) || Spreads(chunk, x + 1, y, z, light) ||
                        Spreads(chunk, x, y, z - 1, light) || Spreads(chunk, x, y, z + 1, light) ||
                        Spreads(chunk, x, y - 1, z, light) || Spreads(chunk, x, y + 1, z, light))
                    {
                        seeds.Add(new Vector3i(x, y, z));
                    }
                }
            }
        }

        return seeds;
    }

    private bool Spreads(Chunk chunk, int x, int y, int z, int light)
    {
        if (x < 0 || x >= Chunk.WIDTH || y < 0 || y >= Chunk.HEIGHT || z < 0 || z >= Chunk.DEPTH)
            return false;

        return WouldBrighten(light, chunk.GetBlock(x, y, z), chunk.GetSkyLight(x, y, z));
    }

    private bool WouldBrighten(int light, BlockType neighbourBlock, int neighbourLight) =>
        ClampSunLight(light - 1 - BlockRegistry.GetBlockOpacity(neighbourBlock)) > neighbourLight;

    private bool WouldBrightenBlock(int light, BlockType neighbourBlock, int neighbourLight) =>
        ClampBlockLight(light - 1 - BlockRegistry.GetBlockOpacity(neighbourBlock)) > neighbourLight;

    /// <summary>Seeds light across a shared chunk face in both directions, since each side was lit without the other</summary>
    public void SeedAcrossBorder(Chunk a, Chunk b)
    {
        int dx = b.ChunkX - a.ChunkX, dz = b.ChunkZ - a.ChunkZ;

        if (Math.Abs(dx) + Math.Abs(dz) != 1)
            return;

        int aOriginX = a.ChunkX * Chunk.WIDTH, aOriginZ = a.ChunkZ * Chunk.DEPTH;
        int bOriginX = b.ChunkX * Chunk.WIDTH, bOriginZ = b.ChunkZ * Chunk.DEPTH;

        for (int t = 0; t < Chunk.WIDTH; t++)
        {
            for (int y = 0; y < Chunk.HEIGHT; y++)
            {
                // (ax,az) is the voxel on a's edge; (bx,bz) is the one it touches on b's edge
                int ax, az, bx, bz;
                if (dx != 0)
                {
                    ax = dx > 0 ? Chunk.WIDTH - 1 : 0;
                    bx = dx > 0 ? 0 : Chunk.WIDTH - 1;
                    az = bz = t;
                }
                else
                {
                    az = dz > 0 ? Chunk.DEPTH - 1 : 0;
                    bz = dz > 0 ? 0 : Chunk.DEPTH - 1;
                    ax = bx = t;
                }

                int la = a.GetSkyLight(ax, y, az);
                int lb = b.GetSkyLight(bx, y, bz);

                if (la > 1 && WouldBrighten(la, b.GetBlock(bx, y, bz), lb))
                {
                    mSkyLightQueue.Enqueue(new LightNode(aOriginX + ax, y, aOriginZ + az));
                }

                if (lb > 1 && WouldBrighten(lb, a.GetBlock(ax, y, az), la))
                {
                    mSkyLightQueue.Enqueue(new LightNode(bOriginX + bx, y, bOriginZ + bz));
                }

                for (int c = 0; c < 3; c++)
                {
                    int ba = GetChannel(a, ax, y, az, c), bb = GetChannel(b, bx, y, bz, c);

                    if (ba > 1 && WouldBrightenBlock(ba, b.GetBlock(bx, y, bz), bb))
                    {
                        mBlockLightQueues[c].Enqueue(new LightNode(aOriginX + ax, y, aOriginZ + az));
                    }

                    if (bb > 1 && WouldBrightenBlock(bb, a.GetBlock(ax, y, az), ba))
                    {
                        mBlockLightQueues[c].Enqueue(new LightNode(bOriginX + bx, y, bOriginZ + bz));
                    }
                }
            }
        }
    }

    /// <summary>Main thread only: both queues are shared across every chunk</summary>
    private void CommitPendingEmitters(Chunk chunk)
    {
        int worldOffsetX = chunk.ChunkX * Chunk.WIDTH;
        int worldOffsetZ = chunk.ChunkZ * Chunk.DEPTH;

        if (chunk.PendingSkyLightSeeds is { } skySeeds)
        {
            foreach (var s in skySeeds)
            {
                mSkyLightQueue.Enqueue(new LightNode(worldOffsetX + s.X, s.Y, worldOffsetZ + s.Z));
            }

            chunk.PendingSkyLightSeeds = null;
        }
    }

    /// <summary>Updates light for a placed block: an opaque block removes light here and down the column, an emitter seeds its own</summary>
    public void OnBlockPlaced(int x, int y, int z, BlockType newBlock)
    {
        if (BlockRegistry.BlocksLight(newBlock))
        {
            byte oldSkyLight = (byte)mWorld.GetSkyLight(x, y, z);
            if (oldSkyLight > 0)
            {
                mWorld.SetSkyLightDirect(x, y, z, 0);
                mSkyRemovalQueue.Enqueue(new LightRemovalNode(x, y, z, oldSkyLight));
                mWorld.MarkChunkDirtyAt(x, z);
            }

            for (int belowY = y - 1; belowY >= 0; belowY--)
            {
                if (BlockRegistry.BlocksLight(mWorld.GetBlock(x, belowY, z)))
                    break;

                int currentSkyLight = mWorld.GetSkyLight(x, belowY, z);
                if (currentSkyLight > 0)
                {
                    mWorld.SetSkyLightDirect(x, belowY, z, 0);
                    mSkyRemovalQueue.Enqueue(new LightRemovalNode(x, belowY, z, (byte)currentSkyLight));
                }
            }

            bool anyBlockLight = false;
            for (int c = 0; c < 3; c++)
            {
                byte oldLight = (byte)GetChannel(mWorld, x, y, z, c);
                if (oldLight <= 0) continue;

                anyBlockLight = true;
                mWorld.SetBlockLightChannelDirect(x, y, z, c, 0);
                mBlockRemovalQueues[c].Enqueue(new LightRemovalNode(x, y, z, oldLight));
            }
            if (anyBlockLight)
            {
                mWorld.MarkChunkDirtyAt(x, z);
            }
        }

        var def = BlockRegistry.Get(newBlock);
        int emission = Math.Min(def.LightEmission, mMaxBlockLight);
        if (emission > 0)
        {
            var (r, g, b) = EmissionColor(def, emission);
            // Only raise each channel to the emitter's colour, so brighter light already here survives
            byte finalR = (byte)Math.Max(r, mWorld.GetBlockLightR(x, y, z));
            byte finalG = (byte)Math.Max(g, mWorld.GetBlockLightG(x, y, z));
            byte finalB = (byte)Math.Max(b, mWorld.GetBlockLightB(x, y, z));
            mWorld.SetBlockLightDirect(x, y, z, finalR, finalG, finalB);
            for (int c = 0; c < 3; c++)
            {
                mBlockLightQueues[c].Enqueue(new LightNode(x, y, z));
            }
            mWorld.MarkChunkDirtyAt(x, z);
        }
    }

    /// <summary>Updates light for a removed block: darkens a lost emitter, opens the sky column, or pulls in neighbour light</summary>
    public void OnBlockRemoved(int x, int y, int z, BlockType oldBlock)
    {
        int oldEmission = BlockRegistry.Get(oldBlock).LightEmission;
        if (oldEmission > 0)
        {
            for (int c = 0; c < 3; c++)
            {
                byte currentLight = (byte)GetChannel(mWorld, x, y, z, c);
                mWorld.SetBlockLightChannelDirect(x, y, z, c, 0);
                mBlockRemovalQueues[c].Enqueue(new LightRemovalNode(x, y, z, currentLight));
            }
            mWorld.MarkChunkDirtyAt(x, z);
        }

        bool hasSkyAccess = true;
        for (int checkY = y + 1; checkY < Chunk.HEIGHT; checkY++)
        {
            if (BlockRegistry.BlocksLight(mWorld.GetBlock(x, checkY, z)))
            {
                hasSkyAccess = false;
                break;
            }
        }

        if (hasSkyAccess)
        {
            mWorld.SetSkyLightDirect(x, y, z, (byte)mMaxSunLight);
            mSkyLightQueue.Enqueue(new LightNode(x, y, z));
            mWorld.MarkChunkDirtyAt(x, z);

            for (int belowY = y - 1; belowY >= 0; belowY--)
            {
                if (BlockRegistry.BlocksLight(mWorld.GetBlock(x, belowY, z)))
                    break;

                mWorld.SetSkyLightDirect(x, belowY, z, (byte)mMaxSunLight);
                mSkyLightQueue.Enqueue(new LightNode(x, belowY, z));
            }
        }
        else if (oldEmission == 0)
        {
            int maxNeighborSkyLight = GetMaxNeighborSkyLight(x, y, z);
            if (maxNeighborSkyLight > 1)
            {
                int write = ClampSunLight(maxNeighborSkyLight - 1);
                mWorld.SetSkyLightDirect(x, y, z, (byte)write);
                mSkyLightQueue.Enqueue(new LightNode(x, y, z));
                mWorld.MarkChunkDirtyAt(x, z);
            }
        }

        if (oldEmission == 0)
        {
            for (int c = 0; c < 3; c++)
            {
                int maxNeighborBlockLight = GetMaxNeighborBlockLight(c, x, y, z);
                if (maxNeighborBlockLight <= 1) continue;

                mWorld.SetBlockLightChannelDirect(x, y, z, c, (byte)(maxNeighborBlockLight - 1));
                mBlockLightQueues[c].Enqueue(new LightNode(x, y, z));
                mWorld.MarkChunkDirtyAt(x, z);
            }
        }
    }

    /// <summary>Drains every queue within one budget, removals first so darkening finishes before relighting</summary>
    public void ProcessTick()
    {
        int updates = 0;

        while (mSkyRemovalQueue.Count > 0 && updates < MAX_UPDATES_PER_TICK)
        {
            updates++;
            ProcessSkyLightRemoval(mSkyRemovalQueue.Dequeue());
        }

        for (int c = 0; c < 3 && updates < MAX_UPDATES_PER_TICK; c++)
        {
            var queue = mBlockRemovalQueues[c];
            while (queue.Count > 0 && updates < MAX_UPDATES_PER_TICK)
            {
                updates++;
                ProcessBlockLightRemoval(c, queue.Dequeue());
            }
        }

        int skyUpdates = ProcessSkyLightQueue((MAX_UPDATES_PER_TICK - updates) / 2);
        updates += skyUpdates;

        int remaining = MAX_UPDATES_PER_TICK - updates;
        for (int c = 0; c < 3; c++)
        {
            remaining -= ProcessBlockLightQueue(c, remaining / (3 - c));
        }
    }

    private int GetMaxNeighborSkyLight(int x, int y, int z)
    {
        int max = 0;
        max = Math.Max(max, mWorld.GetSkyLight(x + 1, y, z));
        max = Math.Max(max, mWorld.GetSkyLight(x - 1, y, z));
        max = Math.Max(max, mWorld.GetSkyLight(x, y + 1, z));
        max = Math.Max(max, mWorld.GetSkyLight(x, y - 1, z));
        max = Math.Max(max, mWorld.GetSkyLight(x, y, z + 1));
        max = Math.Max(max, mWorld.GetSkyLight(x, y, z - 1));
        return max;
    }

    private int GetMaxNeighborBlockLight(int channel, int x, int y, int z)
    {
        int max = 0;
        max = Math.Max(max, GetChannel(mWorld, x + 1, y, z, channel));
        max = Math.Max(max, GetChannel(mWorld, x - 1, y, z, channel));
        max = Math.Max(max, GetChannel(mWorld, x, y + 1, z, channel));
        max = Math.Max(max, GetChannel(mWorld, x, y - 1, z, channel));
        max = Math.Max(max, GetChannel(mWorld, x, y, z + 1, channel));
        max = Math.Max(max, GetChannel(mWorld, x, y, z - 1, channel));
        return max;
    }

    private int ProcessSkyLightQueue(int maxUpdates)
    {
        int updates = 0;

        while (mSkyLightQueue.Count > 0 && updates < maxUpdates)
        {
            var node = mSkyLightQueue.Dequeue();
            updates++;

            int currentLight = mWorld.GetSkyLight(node.X, node.Y, node.Z);

            if (currentLight <= 1)
                continue;

            int newLight = currentLight - 1;
            TryPropagateSky(node.X + 1, node.Y, node.Z, newLight);
            TryPropagateSky(node.X - 1, node.Y, node.Z, newLight);
            TryPropagateSky(node.X, node.Y + 1, node.Z, newLight);
            TryPropagateSky(node.X, node.Y - 1, node.Z, newLight);
            TryPropagateSky(node.X, node.Y, node.Z + 1, newLight);
            TryPropagateSky(node.X, node.Y, node.Z - 1, newLight);
        }

        return updates;
    }

    /// <summary>Only writes and requeues when strictly brighter, which is what makes the fill finish</summary>
    private void TryPropagateSky(int x, int y, int z, int newLight)
    {
        if (y < 0 || y >= Chunk.HEIGHT)
            return;

        int opacity = BlockRegistry.GetBlockOpacity(mWorld.GetBlock(x, y, z));
        int propagatedLight = ClampSunLight(newLight - opacity);

        if (propagatedLight > mWorld.GetSkyLight(x, y, z))
        {
            mWorld.SetSkyLightDirect(x, y, z, (byte)propagatedLight);
            mSkyLightQueue.Enqueue(new LightNode(x, y, z));
            mWorld.MarkChunkDirtyAt(x, z);
        }
    }

    private void ProcessSkyLightRemoval(LightRemovalNode node)
    {
        CheckSkyRemovalNeighbor(node.X + 1, node.Y, node.Z, node.OldLight);
        CheckSkyRemovalNeighbor(node.X - 1, node.Y, node.Z, node.OldLight);
        CheckSkyRemovalNeighbor(node.X, node.Y + 1, node.Z, node.OldLight);
        CheckSkyRemovalNeighbor(node.X, node.Y - 1, node.Z, node.OldLight);
        CheckSkyRemovalNeighbor(node.X, node.Y, node.Z + 1, node.OldLight);
        CheckSkyRemovalNeighbor(node.X, node.Y, node.Z - 1, node.OldLight);
    }

    /// <summary>Dimmer neighbours were lit by this node and darken too; brighter ones have their own source and refill the gap</summary>
    private void CheckSkyRemovalNeighbor(int x, int y, int z, byte oldLight)
    {
        if (y < 0 || y >= Chunk.HEIGHT)
            return;

        int neighborLight = mWorld.GetSkyLight(x, y, z);

        if (neighborLight != 0 && neighborLight < oldLight)
        {
            mWorld.SetSkyLightDirect(x, y, z, 0);
            mSkyRemovalQueue.Enqueue(new LightRemovalNode(x, y, z, (byte)neighborLight));
            mWorld.MarkChunkDirtyAt(x, z);
        }
        else if (neighborLight >= oldLight)
        {
            mSkyLightQueue.Enqueue(new LightNode(x, y, z));
        }
    }

    private int ProcessBlockLightQueue(int channel, int maxUpdates)
    {
        int updates = 0;
        var queue = mBlockLightQueues[channel];

        while (queue.Count > 0 && updates < maxUpdates)
        {
            var node = queue.Dequeue();
            updates++;

            int currentLight = GetChannel(mWorld, node.X, node.Y, node.Z, channel);

            if (currentLight <= 1)
                continue;

            int newLight = currentLight - 1;
            TryPropagateBlock(channel, node.X + 1, node.Y, node.Z, newLight);
            TryPropagateBlock(channel, node.X - 1, node.Y, node.Z, newLight);
            TryPropagateBlock(channel, node.X, node.Y + 1, node.Z, newLight);
            TryPropagateBlock(channel, node.X, node.Y - 1, node.Z, newLight);
            TryPropagateBlock(channel, node.X, node.Y, node.Z + 1, newLight);
            TryPropagateBlock(channel, node.X, node.Y, node.Z - 1, newLight);
        }

        return updates;
    }

    private void TryPropagateBlock(int channel, int x, int y, int z, int newLight)
    {
        if (y < 0 || y >= Chunk.HEIGHT)
            return;

        int opacity = BlockRegistry.GetBlockOpacity(mWorld.GetBlock(x, y, z));
        int propagatedLight = ClampBlockLight(newLight - opacity);

        if (propagatedLight > GetChannel(mWorld, x, y, z, channel))
        {
            mWorld.SetBlockLightChannelDirect(x, y, z, channel, (byte)propagatedLight);
            mBlockLightQueues[channel].Enqueue(new LightNode(x, y, z));
            mWorld.MarkChunkDirtyAt(x, z);
        }
    }

    private void ProcessBlockLightRemoval(int channel, LightRemovalNode node)
    {
        CheckBlockRemovalNeighbor(channel, node.X + 1, node.Y, node.Z, node.OldLight);
        CheckBlockRemovalNeighbor(channel, node.X - 1, node.Y, node.Z, node.OldLight);
        CheckBlockRemovalNeighbor(channel, node.X, node.Y + 1, node.Z, node.OldLight);
        CheckBlockRemovalNeighbor(channel, node.X, node.Y - 1, node.Z, node.OldLight);
        CheckBlockRemovalNeighbor(channel, node.X, node.Y, node.Z + 1, node.OldLight);
        CheckBlockRemovalNeighbor(channel, node.X, node.Y, node.Z - 1, node.OldLight);
    }

    private void CheckBlockRemovalNeighbor(int channel, int x, int y, int z, byte oldLight)
    {
        if (y < 0 || y >= Chunk.HEIGHT)
            return;

        int neighborLight = GetChannel(mWorld, x, y, z, channel);

        if (neighborLight != 0 && neighborLight < oldLight)
        {
            mWorld.SetBlockLightChannelDirect(x, y, z, channel, 0);
            mBlockRemovalQueues[channel].Enqueue(new LightRemovalNode(x, y, z, (byte)neighborLight));
            mWorld.MarkChunkDirtyAt(x, z);
        }
        else if (neighborLight >= oldLight)
        {
            mBlockLightQueues[channel].Enqueue(new LightNode(x, y, z));
        }
    }

    private static int GetChannel(World world, int x, int y, int z, int c) => c switch
    {
        0 => world.GetBlockLightR(x, y, z),
        1 => world.GetBlockLightG(x, y, z),
        _ => world.GetBlockLightB(x, y, z),
    };

    private static int GetChannel(Chunk chunk, int x, int y, int z, int c) => c switch
    {
        0 => chunk.GetBlockLightR(x, y, z),
        1 => chunk.GetBlockLightG(x, y, z),
        _ => chunk.GetBlockLightB(x, y, z),
    };
}
