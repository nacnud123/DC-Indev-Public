using System.Diagnostics;
using DCI.Core;
using DCI.GameEntity;
using DCI.Rendering;
using DCI.Saving;
using DCI.Terrain.Blocks;
using DCI.Terrain.Blocks.Interaction;
using DCI.Terrain.Infinite;

namespace DCI.Terrain;

/// <summary>What kind of thing a World.Raycast call ended up hitting (or nothing at all).</summary>
public enum RaycastHitType
{
    None,
    Block,
    Entity
}

/// <summary>Result of casting a ray through the world (see World.Raycast.cs): block picking and entity targeting.</summary>
public struct RaycastHit
{
    public RaycastHitType Type;

    public float Distance;

    public Vector3i BlockPos;

    public Vector3i? PlacePos;

    public BlockType BlockType;

    public Entity? Entity;

    public static readonly RaycastHit Miss = new() { Type = RaycastHitType.None, Distance = float.MaxValue };
}

/// <summary>The voxel world: chunks, entities, lighting and the remesh queue; split across World.cs, World.Raycast.cs and World.Ticks.cs</summary>
public partial class World
{
    /// <summary>Streaming radius per player in chunks; reaches past the fog so walking forward doesn't stall</summary>
    public int ViewDistanceChunks { get; set; } = 8;

    private readonly LightingEngine mLightingEngine;
    private readonly Frustum mFrustum = new();
    private readonly List<Entity> mEntities = new();

    private readonly InfiniteWorldStreamer mChunkStreamer;
    public InfiniteWorldStreamer Streamer => mChunkStreamer;
    public IEnumerable<Chunk> LoadedChunks => mChunkStreamer.LoadedChunks;

    private readonly List<ChunkObserver> mObservers = new();

    private readonly Queue<(int x, int y, int z, int countdown)> mBlockTickQueue = new();

    /// <summary>Mirrors mBlockTickQueue's positions so ScheduleBlockTick can dedupe without scanning the queue</summary>
    private readonly HashSet<(int, int, int)> mScheduledTickSet = new();

    private readonly HashSet<Chunk> mDirtyChunks = new();

    private readonly List<Chunk> mRebuildOrder = new();
    private readonly Comparison<Chunk> mNearestFirst;
    private Vector3 mRebuildSortCenter;

    private readonly Random mWorldRand;

    private int mRandomTickSeed;

    private const int MAX_CHUNK_REBUILDS_PER_FRAME = 8;

    /// <summary>Remeshing budget per frame in milliseconds, since a full chunk costs far more than an empty one</summary>
    private const double MAX_REBUILD_MILLIS_PER_FRAME = 4.0;

    private const double MAX_LIGHT_MILLIS_PER_FRAME = 2.0;

    public WorldGenSettings Settings { get; }

    public bool IsNether => Settings.IsNether;

    public IReadOnlyList<Entity> Entities => mEntities;

    public int Seed { get; }

    public readonly List<Player> Players = new();

    public void CalculateInitialLightingFor(Chunk chunk) => mLightingEngine.CalculateInitialLighting(chunk);

    /// <summary>Worker thread half of the above; safe while no one else can see the chunk</summary>
    public void SeedChunkLightingOffThread(Chunk chunk) => mLightingEngine.SeedInitialLightingOffThread(chunk);

    public void SeedLightAcrossBorder(Chunk a, Chunk b) => mLightingEngine.SeedAcrossBorder(a, b);

    public int PendingSkyLightNodes => mLightingEngine.PendingSkyLightNodes;

    public Vector3 WorldSpawn { get; set; }

    public BlockType GetBlock(Vector3i p) => GetBlock(p.X, p.Y, p.Z);
    public void SetBlock(Vector3i p, BlockType t) => SetBlock(p.X, p.Y, p.Z, t);
    public void SetBlockDirect(Vector3i p, BlockType t) => SetBlockDirect(p.X, p.Y, p.Z, t);
    public int GetMetadata(Vector3i p) => GetMetadata(p.X, p.Y, p.Z);
    public void SetMetadata(Vector3i p, byte v) => SetMetadata(p.X, p.Y, p.Z, v);

    private const int BIG_OAK_ONE_IN = 10;

    /// <summary>chunkSourceFactory is a factory, not a plain IChunkSource, because a source needs this World, which doesn't exist yet</summary>
    public World(int seed, WorldGenSettings? settings = null, Func<World, IChunkSource>? chunkSourceFactory = null)
    {
        Seed = seed;
        Settings = settings ?? WorldGenSettings.Build((int)WorldTheme.Normal);

        mLightingEngine = new LightingEngine(this);
        mNearestFirst = (a, b) => DistanceToSortCenterSq(a).CompareTo(DistanceToSortCenterSq(b));

        mWorldRand = new Random();
        mRandomTickSeed = mWorldRand.Next();

        var factory = chunkSourceFactory ?? GenerateLocally;
        mChunkStreamer = new InfiniteWorldStreamer(this, factory(this));
    }

    private static IChunkSource GenerateLocally(World world) =>
        new GeneratingChunkSource(world, new InfiniteTerrainGenerator(world.Seed),
            Serialization.SaveLocation());

    public void PrimeAround(Vector3 center, int radiusChunks, int timeoutMs = 30000,
        IReadOnlyList<ChunkObserver>? alsoKeep = null)
    {
        var timer = Stopwatch.StartNew();
        while (true)
        {
            var (loaded, wanted) = PrimeStep(center, radiusChunks, budgetMs: 50, alsoKeep);
            if (loaded == wanted)
                break;

            if (timer.ElapsedMilliseconds >= timeoutMs)
            {
                Console.WriteLine($"[World] PrimeAround({center}, r={radiusChunks}) timed out; starting anyway");
                return;
            }
        }

        FinishPrime();
    }

    public (int Loaded, int Wanted) PrimeStep(Vector3 center, int radiusChunks, int budgetMs = 25,
        IReadOnlyList<ChunkObserver>? alsoKeep = null)
    {
        var observers = new List<ChunkObserver>() { new(-1, center, radiusChunks) };

        if (alsoKeep != null)
        {
            observers.AddRange(alsoKeep);
        }

        var wanted = ChunkMath.CircleAround(ChunkMath.ToChunkCoord(center), radiusChunks).ToList();

        var timer = Stopwatch.StartNew();
        int loaded;
        while (true)
        {
            mChunkStreamer.Update(observers);
            loaded = wanted.Count(c => mChunkStreamer.GetChunk(c.X, c.Z) != null);
            if (loaded == wanted.Count || timer.ElapsedMilliseconds >= budgetMs)
                return (loaded, wanted.Count);

            Thread.Sleep(1);
        }
    }

    public void FinishPrime()
    {
        for (int i = 0; i < 64 && mLightingEngine.HasPendingUpdates; i++)
        {
            mLightingEngine.ProcessTick();
        }

        foreach (var chunk in mChunkStreamer.LoadedChunks)
        {
            chunk.RebuildMeshIfDirty();
        }
    }

    public void TickStreaming(Vector3 simulationCenter)
    {
        mChunkStreamer.Update(BuildObservers(simulationCenter));
    }

    public void Update(Vector3 simulationCenter)
    {
        // Lighting runs before remeshing so meshes see this edit's settled light
        using var allocLight = AllocProbe.Measure("lighting");
        var lightTimer = Stopwatch.StartNew();
        while (mLightingEngine.HasPendingUpdates &&
               lightTimer.Elapsed.TotalMilliseconds < MAX_LIGHT_MILLIS_PER_FRAME)
        {
            mLightingEngine.ProcessTick();
        }

        mDirtyChunks.RemoveWhere(chunk => mChunkStreamer.GetChunk(chunk.ChunkX, chunk.ChunkZ) != chunk);

        // Nearest first, so the block under the crosshair remeshes before distant ones
        mRebuildSortCenter = simulationCenter;
        mRebuildOrder.Clear();
        mRebuildOrder.AddRange(mDirtyChunks);
        mRebuildOrder.Sort(mNearestFirst);

        int rebuilt = 0;
        var rebuildTimer = Stopwatch.StartNew();

        foreach (var chunk in mRebuildOrder)
        {
            if (rebuilt >= MAX_CHUNK_REBUILDS_PER_FRAME ||
                rebuildTimer.Elapsed.TotalMilliseconds >= MAX_REBUILD_MILLIS_PER_FRAME)
                break;

            // Meshes every loaded chunk, not just simulated ones, so the outer ring isn't left blank
            using (AllocProbe.Measure("meshRebuild"))
            {
                chunk.RebuildMeshIfDirty();
            }

            mDirtyChunks.Remove(chunk);
            rebuilt++;
        }
    }

    private float DistanceToSortCenterSq(Chunk chunk)
    {
        float dx = chunk.ChunkX * Chunk.WIDTH + Chunk.WIDTH * 0.5f - mRebuildSortCenter.X;
        float dz = chunk.ChunkZ * Chunk.DEPTH + Chunk.DEPTH * 0.5f - mRebuildSortCenter.Z;
        return dx * dx + dz * dz;
    }

    private IReadOnlyList<ChunkObserver> BuildObservers(Vector3 simulationCenter)
    {
        mObservers.Clear();

        foreach (var player in Players)
        {
            mObservers.Add(new ChunkObserver(player.Id, player.Position, ViewDistanceChunks));
        }

        if (mObservers.Count == 0)
        {
            mObservers.Add(new ChunkObserver(-1, simulationCenter, ViewDistanceChunks));
        }

        return mObservers;
    }

    public bool ServerDrivenBlockTicks;

    private void CollideWithBlocks(Entity entity)
    {
        var box = entity.GetBoundingBox();
        int minX = (int)MathF.Floor(box.Min.X + 0.001f), maxX = (int)MathF.Floor(box.Max.X - 0.001f);
        int minY = (int)MathF.Floor(box.Min.Y - 0.01f), maxY = (int)MathF.Floor(box.Max.Y - 0.001f);
        int minZ = (int)MathF.Floor(box.Min.Z + 0.001f), maxZ = (int)MathF.Floor(box.Max.Z - 0.001f);

        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    BlockRegistry.Get(GetBlock(x, y, z)).OnEntityCollided(this, x, y, z, entity);
                }
            }
        }
    }

    private readonly List<Entity> mPushable = new();

    private const float MOB_PUSH_SHARE = 0.25f;
    public const float PLAYER_PUSH_SHARE = 0.5f;

    private void PushMobsApart()
    {
        for (int i = 0; i < mPushable.Count; i++)
        {
            var a = mPushable[i];
            for (int j = i + 1; j < mPushable.Count; j++)
            {
                var b = mPushable[j];
                if (a.Vehicle == b || b.Vehicle == a)
                    continue;

                float minDist = (a.Width + b.Width) * 0.5f;
                float dx = b.Position.X - a.Position.X, dz = b.Position.Z - a.Position.Z;
                if (MathF.Abs(dx) >= minDist || MathF.Abs(dz) >= minDist ||
                    !a.GetBoundingBox().Intersects(b.GetBoundingBox()))
                    continue;

                float dist = MathF.Sqrt(dx * dx + dz * dz);
                Vector3 dir = dist > 0.001f ? new Vector3(dx / dist, 0f, dz / dist) : Vector3.UnitX;
                Vector3 push = dir * (MathF.Max(minDist - dist, 0f) * MOB_PUSH_SHARE);

                a.Position += Physics.MoveWithCollision(this, a.GetBoundingBox(), -push);
                b.Position += Physics.MoveWithCollision(this, b.GetBoundingBox(), push);
            }
        }

        foreach (var player in Players)
        {
            PushMobsFromPlayer(player);
        }
    }

    private void PushMobsFromPlayer(Player player)
    {
        if (!player.IsAlive || player.IsSleeping || player.Vehicle != null)
            return;

        var playerBox = player.GetBoundingBox();
        foreach (var mob in mPushable)
        {
            if (mob.Rider == player || !mob.GetBoundingBox().Intersects(playerBox))
                continue;

            float minDist = (player.Width + mob.Width) * 0.5f;
            float dx = mob.Position.X - player.Position.X, dz = mob.Position.Z - player.Position.Z;
            float dist = MathF.Sqrt(dx * dx + dz * dz);
            Vector3 dir = dist > 0.001f ? new Vector3(dx / dist, 0f, dz / dist) : Vector3.UnitX;
            Vector3 push = dir * (MathF.Max(minDist - dist, 0f) * PLAYER_PUSH_SHARE);

            mob.Position += Physics.MoveWithCollision(this, mob.GetBoundingBox(), push);
        }

        foreach (var entity in mEntities)
        {
            if (entity is MinecartEntity cart)
            {
                cart.PushFrom(player);
            }
        }
    }

    public void TickEntities()
    {
        mPushable.Clear();
        for (int e = 0; e < mEntities.Count; e++)
        {
            mEntities[e].BeginTick();

            // Before the freeze check, so a mob that dies over an unloaded chunk doesn't lie there forever
            if (mEntities[e].IsDying)
            {
                if (++mEntities[e].DeathTicks >= Entity.DEATH_TICKS)
                {
                    GameContext.Current?.ParticleSystem?.SpawnDeathPuff(mEntities[e].Position, mEntities[e].Width,
                        mEntities[e].Health);
                }

                continue;
            }

            // Entities over an unloaded chunk are frozen until it loads again
            var pos = mEntities[e].Position;
            if (mEntities[e] is not Player && mChunkStreamer.GetChunk(
                    (int)MathF.Floor(pos.X / Chunk.WIDTH), (int)MathF.Floor(pos.Z / Chunk.DEPTH)) == null)
                continue;

            if (mEntities[e].IsRemoteProxy)
            {
                mEntities[e].TickProxy(this);
            }
            else
            {
                mEntities[e].Tick(this);
            }

            // Living solid mobs only: boats and minecarts have their own rules, and a client's proxies follow the server
            if (mEntities[e] is { IsPhysicallySolid: true, IsAlive: true, IsRemoteProxy: false, CurrentAI: not null })
            {
                mPushable.Add(mEntities[e]);
            }

            mEntities[e].TickHurtResistance();

            var feet = mEntities[e].Position;
            int fx = (int)MathF.Floor(feet.X), fy = (int)MathF.Floor(feet.Y), fz = (int)MathF.Floor(feet.Z);
            BlockRegistry.Get(GetBlock(fx, fy, fz)).OnEntityInside(this, fx, fy, fz, mEntities[e]);
            CollideWithBlocks(mEntities[e]);
        }

        PushMobsApart();

        // Players tick outside mEntities (the host drives them), but still trip pressure plates and the like
        foreach (var player in Players)
        {
            player.TickHurtResistance();
            if (!player.IsAlive)
                continue;

            var feet = player.Position;
            int fx = (int)MathF.Floor(feet.X), fy = (int)MathF.Floor(feet.Y), fz = (int)MathF.Floor(feet.Z);
            BlockRegistry.Get(GetBlock(fx, fy, fz)).OnEntityInside(this, fx, fy, fz, player);
            CollideWithBlocks(player);
        }

        for (int e = mEntities.Count - 1; e >= 0; e--)
        {
            if (!mEntities[e].IsAlive && !mEntities[e].IsDying)
            {
                mEntities[e].Dispose();
                mEntities.RemoveAt(e);
            }
        }
    }

    public void AddEntity(Entity entity)
    {
        entity.World = this;
        mEntities.Add(entity);
    }

    public void RemoveEntity(Entity entity)
    {
        entity.IsAlive = false;
        mEntities.Remove(entity);
        entity.Dispose();
    }

    public void RenderEntities(Matrix4x4 view, Matrix4x4 projection, Vector3 cameraPos, float renderDistance)
    {
        float renderDistSq = renderDistance * renderDistance;

        foreach (var entity in mEntities)
        {
            float dx = entity.Position.X - cameraPos.X;
            float dz = entity.Position.Z - cameraPos.Z;

            if (dx * dx + dz * dz > renderDistSq)
                continue;

            entity.Render(this, view, projection);
        }
    }

    /// <summary>Use instead of GameContext.Current.GetPlayer, which is the *local* player and null on a server.</summary>
    public Player? NearestPlayerTo(Vector3 position)
    {
        Player? nearest = null;
        float nearestSq = float.MaxValue;

        foreach (var player in Players)
        {
            float distSq = Vector3.DistanceSquared(player.Position, position);
            if (distSq >= nearestSq)
                continue;

            nearestSq = distSq;
            nearest = player;
        }

        return nearest;
    }

    public float DistanceToNearestPlayer(Vector3 position)
    {
        var nearest = NearestPlayerTo(position);
        return nearest == null ? float.MaxValue : (nearest.Position - position).Length();
    }

    public Vector3 FindSpawnPosition(int x, int z)
    {
        for (int y = Chunk.HEIGHT - 1; y >= 0; y--)
        {
            BlockType block = GetBlock(x, y, z);
            if (block == BlockType.Leaves || block == BlockType.Wood)
                continue;

            if (block != BlockType.Air && BlockRegistry.IsSolid(block))
                return new Vector3(x + 0.5f, y + 1, z + 0.5f);
        }

        return new Vector3(x + 0.5f, Chunk.HEIGHT / 2, z + 0.5f);
    }

    public Vector3 FindLandSpawn(int radiusChunks = 2)
    {
        var rng = new Random(Seed);
        int x = 0, z = 0;
        for (int tries = 0; tries < 200; tries++)
        {
            PrimeAround(new Vector3(x, 0, z), radiusChunks: 0);
            if (IsDryColumn(x, z))
                break;

            x += rng.Next(64) - rng.Next(64);
            z += rng.Next(64) - rng.Next(64);
        }

        PrimeAround(new Vector3(x, 0, z), radiusChunks);
        return FindSpawnPosition(x, z);
    }

    private bool IsDryColumn(int x, int z)
    {
        for (int y = Chunk.HEIGHT - 1; y >= 0; y--)
        {
            var block = GetBlock(x, y, z);
            if (block is BlockType.Air or BlockType.Leaves or BlockType.Wood)
                continue;

            return BlockRegistry.IsSolid(block);
        }

        return false;
    }

    /// <summary>Shift not divide: floors toward negative infinity, which negative world coords need</summary>
    private Chunk? ChunkAt(int worldX, int worldZ) => mChunkStreamer.GetChunk(worldX >> 4, worldZ >> 4);

    public BlockType GetBlock(int worldX, int worldY, int worldZ)
    {
        if (worldY is < 0 or >= Chunk.HEIGHT)
            return BlockType.Air;

        return ChunkAt(worldX, worldZ)?.GetBlock(worldX & 15, worldY, worldZ & 15) ?? BlockType.Air;
    }

    public int GetSkyLight(int worldX, int worldY, int worldZ)
    {
        switch (worldY)
        {
            case < 0:
                // Below the world: treat as solid ground in shadow
                return 0;
            case >= Chunk.HEIGHT:
                return 15;
        }

        // Unloaded chunks count as open sky
        return ChunkAt(worldX, worldZ)?.GetSkyLight(worldX & 15, worldY, worldZ & 15) ?? 15;
    }

    /// <summary>No propagation. Used internally by LightingEngine's BFS; other callers should go through SetBlock.</summary>
    public void SetSkyLightDirect(int worldX, int worldY, int worldZ, byte level)
    {
        if (worldY is < 0 or >= Chunk.HEIGHT)
            return;

        ChunkAt(worldX, worldZ)?.SetSkyLightDirect(worldX & 15, worldY, worldZ & 15, level);
    }

    public int GetBlockLight(int worldX, int worldY, int worldZ)
    {
        if (worldY is < 0 or >= Chunk.HEIGHT)
            return 0;

        return ChunkAt(worldX, worldZ)?.GetBlockLight(worldX & 15, worldY, worldZ & 15) ?? 0;
    }


    public int GetBlockLightR(int worldX, int worldY, int worldZ)
    {
        if (worldY is < 0 or >= Chunk.HEIGHT)
            return 0;

        return ChunkAt(worldX, worldZ)?.GetBlockLightR(worldX & 15, worldY, worldZ & 15) ?? 0;
    }

    public int GetBlockLightG(int worldX, int worldY, int worldZ)
    {
        if (worldY is < 0 or >= Chunk.HEIGHT)
            return 0;

        return ChunkAt(worldX, worldZ)?.GetBlockLightG(worldX & 15, worldY, worldZ & 15) ?? 0;
    }

    public int GetBlockLightB(int worldX, int worldY, int worldZ)
    {
        if (worldY is < 0 or >= Chunk.HEIGHT)
            return 0;

        return ChunkAt(worldX, worldZ)?.GetBlockLightB(worldX & 15, worldY, worldZ & 15) ?? 0;
    }

    public void SetBlockLightDirect(int worldX, int worldY, int worldZ, byte r, byte g, byte b)
    {
        if (worldY is < 0 or >= Chunk.HEIGHT)
            return;

        ChunkAt(worldX, worldZ)?.SetBlockLightDirect(worldX & 15, worldY, worldZ & 15, r, g, b);
    }

    public void SetBlockLightChannelDirect(int worldX, int worldY, int worldZ, int channel, byte level)
    {
        if (worldY is < 0 or >= Chunk.HEIGHT)
            return;

        ChunkAt(worldX, worldZ)?.SetBlockLightChannelDirect(worldX & 15, worldY, worldZ & 15, channel, level);
    }

    public int GetMetadata(int worldX, int worldY, int worldZ)
    {
        if (worldY is < 0 or >= Chunk.HEIGHT)
            return 0;

        return ChunkAt(worldX, worldZ)?.GetMetadata(worldX & 15, worldY, worldZ & 15) ?? 0;
    }

    /// <summary>Marks the chunk dirty too: metadata changes affect mesh shape/orientation for stairs/torches, and a fluid's level moves the corners its neighbours share, including ones in the next chunk</summary>
    public void SetMetadata(int worldX, int worldY, int worldZ, byte value)
    {
        if (worldY is < 0 or >= Chunk.HEIGHT)
            return;

        var chunk = ChunkAt(worldX, worldZ);
        if (chunk == null)
            return;

        chunk.SetMetadata(worldX & 15, worldY, worldZ & 15, value);
        chunk.MarkDirty();
        MarkBorderNeighborsDirty(worldX >> 4, worldZ >> 4, worldX & 15, worldZ & 15);

        RecordChange(worldX, worldY, worldZ, chunk.GetBlock(worldX & 15, worldY, worldZ & 15),
            (byte)GetMetadata(worldX, worldY, worldZ));
    }

    public Chunk? GetChunk(int chunkX, int chunkZ) => mChunkStreamer.GetChunk(chunkX, chunkZ);

    public void NotifyDirty(Chunk chunk)
    {
        mDirtyChunks.Add(chunk);
    }

    public void MarkChunkDirtyAt(int worldX, int worldZ)
    {
        var chunk = ChunkAt(worldX, worldZ);
        if (chunk == null)
            return;

        chunk.MarkDirty();
        MarkBorderNeighborsDirty(worldX >> 4, worldZ >> 4, worldX & 15, worldZ & 15);
    }

    private void MarkBorderNeighborsDirty(int chunkX, int chunkZ, int localX, int localZ)
    {
        int dx = localX == 0 ? -1 : localX == Chunk.WIDTH - 1 ? 1 : 0;
        int dz = localZ == 0 ? -1 : localZ == Chunk.DEPTH - 1 ? 1 : 0;

        if (dx != 0)
        {
            mChunkStreamer.GetChunk(chunkX + dx, chunkZ)?.MarkDirty();
        }

        if (dz != 0)
        {
            mChunkStreamer.GetChunk(chunkX, chunkZ + dz)?.MarkDirty();
        }

        if (dx != 0 && dz != 0)
        {
            mChunkStreamer.GetChunk(chunkX + dx, chunkZ + dz)?.MarkDirty();
        }
    }

    /// <summary>Raw write with no lighting, hooks, ticks or dirty marking, for big generation batches</summary>
    public void SetBlockDirect(int worldX, int worldY, int worldZ, BlockType type)
    {
        if (worldY < 0 || worldY >= Chunk.HEIGHT)
            return;

        ChunkAt(worldX, worldZ)?.SetBlock(worldX & 15, worldY, worldZ & 15, type);

        RecordChange(worldX, worldY, worldZ, type, (byte)GetMetadata(worldX, worldY, worldZ));
    }

    /// <summary>Block, metadata and lighting only, without hooks or ticks; the server already ran those</summary>
    public void SetBlockFromServer(int worldX, int worldY, int worldZ, BlockType type, byte metadata)
    {
        if (worldY < 0 || worldY >= Chunk.HEIGHT)
            return;

        var chunk = ChunkAt(worldX, worldZ);
        if (chunk == null)
            return;

        int localX = worldX & 15, localZ = worldZ & 15;
        var oldBlock = chunk.GetBlock(localX, worldY, localZ);

        chunk.SetBlock(localX, worldY, localZ, type);
        chunk.SetMetadata(localX, worldY, localZ, metadata);

        if (oldBlock == BlockType.MobSpawner && type != BlockType.MobSpawner)
        {
            SpawnerIndex.Remove(this, new Vector3i(worldX, worldY, worldZ));
        }
        else if (type == BlockType.MobSpawner && oldBlock != BlockType.MobSpawner)
        {
            SpawnerIndex.Add(this, new Vector3i(worldX, worldY, worldZ));
        }

        if (oldBlock != BlockType.Air)
        {
            mLightingEngine.OnBlockRemoved(worldX, worldY, worldZ, oldBlock);
        }

        if (type != BlockType.Air)
        {
            mLightingEngine.OnBlockPlaced(worldX, worldY, worldZ, type);
        }

        chunk.MarkDirty();
        MarkBorderNeighborsDirty(worldX >> 4, worldZ >> 4, localX, localZ);
    }

    public void SetMetadataDirect(int worldX, int worldY, int worldZ, byte value)
    {
        if (worldY is < 0 or >= Chunk.HEIGHT || ChunkAt(worldX, worldZ) is not { } chunk)
            return;

        chunk.SetMetadata(worldX & 15, worldY, worldZ & 15, value);
        chunk.HasChunkBeenModified = true;
    }

    public void SetChunkAsModified(int worldX, int worldY, int worldZ)
    {
        if (worldY < 0 || worldY >= Chunk.HEIGHT)
            return;

        var chunk = ChunkAt(worldX, worldZ);
        if (chunk != null)
            chunk.HasChunkBeenModified = true;
    }

    public bool IsChunkModified(int worldX, int worldZ) => ChunkAt(worldX, worldZ)?.HasChunkBeenModified == true;

    public void MarkAllChunksWithBlocksAsModified()
    {
        foreach (var chunk in mChunkStreamer.LoadedChunks)
        {
            chunk.HasChunkBeenModified = true;
        }
    }

    /// <summary>Unlike SetBlockDirect, updates lighting and calls OnRemoved/OnPlaced (e.g. a door taking its other half with it).</summary>
    public void SetBlock(int worldX, int worldY, int worldZ, BlockType type)
    {
        if (worldY < 0 || worldY >= Chunk.HEIGHT)
            return;

        var chunk = ChunkAt(worldX, worldZ);
        if (chunk == null)
            return;

        int localX = worldX & 15;
        int localZ = worldZ & 15;

        var oldBlock = chunk.GetBlock(localX, worldY, localZ);
        // Read before SetBlock clears the metadata, so OnRemoved can be given it
        byte oldMetadata = (byte)GetMetadata(worldX, worldY, worldZ);
        chunk.SetBlock(localX, worldY, localZ, type);

        if (oldBlock != BlockType.Air)
        {
            mLightingEngine.OnBlockRemoved(worldX, worldY, worldZ, oldBlock);
            if (type == BlockType.Air)
            {
                BlockRegistry.Get(oldBlock).OnRemoved(this, worldX, worldY, worldZ, oldMetadata);
            }
        }

        if (type != BlockType.Air)
        {
            mLightingEngine.OnBlockPlaced(worldX, worldY, worldZ, type);
        }

        if (type != BlockType.Air)
        {
            BlockRegistry.Get(type).OnPlaced(this, worldX, worldY, worldZ);
        }

        // ScheduleNeighborTicks below only wakes neighbors, never this new block itself
        if (BlockRegistry.IsFluid(type) || type is BlockType.VoltiteWire || DoorBlock.IsDoor(type))
        {
            ScheduleBlockTick(worldX, worldY, worldZ);
        }

        ScheduleNeighborTicks(worldX, worldY, worldZ);

        MarkBorderNeighborsDirty(worldX >> 4, worldZ >> 4, localX, localZ);

        if (oldBlock != BlockType.Air && type == BlockType.Air)
        {
            var above = GetBlock(worldX, worldY + 1, worldZ);
            if (above != BlockType.Air && BlockRegistry.NeedsSupportBelow(above))
            {
                bool isWallTorch = above == BlockType.Torch && GetMetadata(worldX, worldY + 1, worldZ) > 0;
                if (!isWallTorch)
                {
                    byte aboveMeta = (byte)GetMetadata(worldX, worldY + 1, worldZ);
                    SetBlock(worldX, worldY + 1, worldZ, BlockType.Air);
                    GameContext.Current?.ParticleSystem?.SpawnBlockBreakParticles(
                        new Vector3(worldX, worldY + 1, worldZ), above);
                    DropBlockItem(worldX, worldY + 1, worldZ, above, aboveMeta);
                }
            }

            BreakUnsupportedWallMount(worldX - 1, worldY, worldZ, 3, BlockType.Torch, BlockType.Lever,
                BlockType.StoneButton, BlockType.VoltiteTorchLit, BlockType.VoltiteTorchOff);
            BreakUnsupportedWallMount(worldX + 1, worldY, worldZ, 4, BlockType.Torch, BlockType.Lever,
                BlockType.StoneButton, BlockType.VoltiteTorchLit, BlockType.VoltiteTorchOff);
            BreakUnsupportedWallMount(worldX, worldY, worldZ - 1, 2, BlockType.Torch, BlockType.Lever,
                BlockType.StoneButton, BlockType.VoltiteTorchLit, BlockType.VoltiteTorchOff);
            BreakUnsupportedWallMount(worldX, worldY, worldZ + 1, 1, BlockType.Torch, BlockType.Lever,
                BlockType.StoneButton, BlockType.VoltiteTorchLit, BlockType.VoltiteTorchOff);
        }

        RecordChange(worldX, worldY, worldZ, type, (byte)GetMetadata(worldX, worldY, worldZ));
    }

    private void BreakUnsupportedWallTorch(int x, int y, int z, int expectedMeta)
    {
        var block = GetBlock(x, y, z);
        if (block == BlockType.Torch && GetMetadata(x, y, z) == expectedMeta)
        {
            SetBlock(x, y, z, BlockType.Air);
            GameContext.Current?.ParticleSystem?.SpawnBlockBreakParticles(new Vector3(x, y, z), block);
        }
    }

    private void BreakUnsupportedWallLever(int x, int y, int z, int expectedAttachment)
    {
        var block = GetBlock(x, y, z);
        if (block == BlockType.Lever && (GetMetadata(x, y, z) & 7) == expectedAttachment)
        {
            SetBlock(x, y, z, BlockType.Air);
            GameContext.Current?.ParticleSystem?.SpawnBlockBreakParticles(new Vector3(x, y, z), block);
        }
    }

    private void BreakUnsupportedWallButton(int x, int y, int z, int expectedAttachment)
    {
        var block = GetBlock(x, y, z);
        if (block == BlockType.StoneButton && (GetMetadata(x, y, z) & 7) == expectedAttachment)
        {
            SetBlock(x, y, z, BlockType.Air);
            GameContext.Current?.ParticleSystem?.SpawnBlockBreakParticles(new Vector3(x, y, z), block);
        }
    }

    /// <summary>TODO: Update to use new tree generation / look</summary>
    public void GrowTree(int x, int y, int z)
    {
        const int trunkHeight = 6;
        const int leavesRadius = 2;
        const int leavesMinY = 4;
        const int leavesMaxY = 8;

        for (int lx = -leavesRadius; lx <= leavesRadius; lx++)
        {
            for (int ly = leavesMinY; ly <= leavesMaxY; ly++)
            {
                for (int lz = -leavesRadius; lz <= leavesRadius; lz++)
                {
                    if (GetBlock(x + lx, y + ly, z + lz) == BlockType.Air)
                    {
                        SetBlock(x + lx, y + ly, z + lz, BlockType.Leaves);
                    }
                }
            }
        }

        for (int ty = 0; ty < trunkHeight; ty++)
        {
            SetBlock(x, y + ty, z, BlockType.Wood);
        }
    }

    public void GrowTree(int x, int y, int z, TreeShape species, Random rng)
    {
        if (species == TreeShape.Oak && rng.Next(BIG_OAK_ONE_IN) == 0)
        {
            // The sapling blocks its own trunk check, so it goes first and comes back if there's no room
            SetBlock(x, y, z, BlockType.Air);
            if (new BigOakTree(new WorldCanvas(this), rng, checkSpace: true).Grow(x, y, z))
                return;

            // No small tree instead: the sapling waits for its next roll
            SetBlock(x, y, z, BlockType.Sapling);
            SetMetadata(x, y, z, (byte)species);
            return;
        }

        TreeShapes.Grow(new WorldCanvas(this), species, x, y, z, rng);
    }

    public bool GrowHugeMushroom(int x, int y, int z, bool red, Random rng) =>
        HugeMushrooms.Grow(new WorldCanvas(this), x, y, z, red, rng);

    private sealed class WorldCanvas(World world) : ITreeCanvas
    {
        public BlockType Get(int x, int y, int z) => world.GetBlock(x, y, z);

        public void Set(int x, int y, int z, BlockType block, byte metadata)
        {
            world.SetBlock(x, y, z, block);
            world.SetMetadata(x, y, z, metadata);
            world.SetChunkAsModified(x, y, z);
        }
    }

    private void BreakUnsupportedWallMount(int x, int y, int z, int expectedAttachment, params BlockType[] types)
    {
        var block = GetBlock(x, y, z);
        if (Array.IndexOf(types, block) < 0 || (GetMetadata(x, y, z) & 7) != expectedAttachment)
            return;

        byte meta = (byte)GetMetadata(x, y, z);
        SetBlock(x, y, z, BlockType.Air);
        GameContext.Current?.ParticleSystem?.SpawnBlockBreakParticles(new Vector3(x, y, z), block);
        DropBlockItem(x, y, z, block, meta);
    }

    internal void DropBlockItem(int x, int y, int z, BlockType block, byte metadata)
    {
        if (ServerDrivenBlockTicks || BlockRegistry.GetDrop(block, metadata) is not { } drop)
            return;

        DroppedItemEntity.SpawnEach(this, new Vector3(x + .5f, y + .5f, z + .5f), drop, spread: 0.7f);
    }

    public void Dispose()
    {
        foreach (var entity in mEntities)
        {
            entity.Dispose();
        }

        mEntities.Clear();

        mChunkStreamer.Dispose();
        mDirtyChunks.Clear();
    }

    public byte GetBiome(int worldX, int worldZ)
    {
        var chunk = ChunkAt(worldX, worldZ);
        if (chunk == null)
            return (byte)BiomeType.Plains;

        return chunk.Biomes[(worldX & 15) + (worldZ & 15) * Chunk.WIDTH];
    }

    public int SaveModifiedChunks()
    {
        mPortals?.Save();
        return mChunkStreamer.SaveModified();
    }

    private PortalIndex? mPortals;

    public PortalIndex Portals => mPortals ??= new PortalIndex(mChunkStreamer.SaveDirectory);

    public void MarkAllChunksDirty()
    {
        foreach (var chunk in LoadedChunks)
        {
            chunk.MarkDirty();
        }
    }
}