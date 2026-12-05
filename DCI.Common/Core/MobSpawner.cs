using DCI.GameEntity;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.Core;

/// <summary>Spawns hostile and passive mobs around players each tick, and despawns distant ones.</summary>
public class MobSpawner
{
    private const int MIN_PLAYER_DIST_SQ = 32 * 32;
    private const int HOSTILE_LOOPS_PER_TICK = 4;
    private const int PASSIVE_LOOPS_PER_TICK = 1;
    /// <summary>Outer scatter picks a candidate column, inner scatter random walks near it, so mobs spawn in packs</summary>
    private const int OUTER_SCATTER = 2;
    private const int INNER_SCATTER = 3;
    /// <summary>With infinite terrain there's no "whole world" to sample, so candidates are drawn from a box around the player instead</summary>
    private const int SPAWN_RADIUS = 128;

    private int SpawnRadius => Math.Min(SPAWN_RADIUS, mWorld.ViewDistanceChunks * Chunk.WIDTH);
    private const int HOSTILE_CAP_PER_PLAYER = 160;
    private const int PASSIVE_CAP_PER_PLAYER = 30;
    private const int PIGMAN_CAP_PER_PLAYER = 12;
    private const int GHAST_CAP_PER_PLAYER = 2;

    private readonly World mWorld;
    private readonly Random mRandom;

    private const int MAX_HOSTILE_PER_CHUNK = 4, MAX_PASSIVE_PER_CHUNK = 2;

    private const float DESPAWN_DIST = 128;
    private const int FAR_DESPAWN_CHANCE = 800;

    private readonly Dictionary<(int ChunkX, int ChunkZ), (int Hostile, int Passive)> mChunkCounts = new();

    public MobSpawner(World world, Random random)
    {
        mWorld = world;
        mRandom = random;
    }

    private static (int ChunkX, int ChunkZ) ChunkOf(float x, float z) =>
        ((int)MathF.Floor(x / Chunk.WIDTH), (int)MathF.Floor(z / Chunk.DEPTH));

    private void RefreshChunkCounts()
    {
        mChunkCounts.Clear();
        foreach (var e in mWorld.Entities)
        {
            if (!e.IsAlive)
                continue;

            bool isHostile = e.SpawnGroup == SpawnGroup.Hostile;
            bool isPassive = e.SpawnGroup == SpawnGroup.Passive;
            if (!isHostile && !isPassive)
                continue;

            var key = ChunkOf(e.Position.X, e.Position.Z);
            mChunkCounts.TryGetValue(key, out var counts);
            mChunkCounts[key] = isHostile ? (counts.Hostile + 1, counts.Passive) : (counts.Hostile, counts.Passive + 1);
        }
    }

    private bool ChunkHasRoom(float x, float z, bool hostile)
    {
        mChunkCounts.TryGetValue(ChunkOf(x, z), out var counts);
        return hostile ? counts.Hostile < MAX_HOSTILE_PER_CHUNK : counts.Passive < MAX_PASSIVE_PER_CHUNK;
    }

    private void RecordChunkSpawn(float x, float z, bool hostile)
    {
        var key = ChunkOf(x, z);
        mChunkCounts.TryGetValue(key, out var counts);
        mChunkCounts[key] = hostile ? (counts.Hostile + 1, counts.Passive) : (counts.Hostile, counts.Passive + 1);
    }

    private void DespawnFarMobs()
    {
        var players = mWorld.Players;
        if (players.Count == 0)
            return;

        foreach (var e in mWorld.Entities)
        {
            if (!e.IsAlive || !e.CanDespawn)
                continue;

            float nearestDistSq = float.MaxValue;
            foreach (var p in players)
            {
                float d = (e.Position - p.Position).LengthSquared();
                if (d < nearestDistSq)
                    nearestDistSq = d;
            }

            if (nearestDistSq > DESPAWN_DIST * DESPAWN_DIST)
            {
                e.Despawn();
            }
            else if (nearestDistSq > (DESPAWN_DIST * 0.5f) * (DESPAWN_DIST * 0.5f) && mRandom.Next(FAR_DESPAWN_CHANCE) == 0)
            {
                e.Despawn();
            }
        }
    }

    private static bool Peaceful => GameContext.Current.Difficulty == Difficulty.Peaceful;

    private void RemoveHostiles()
    {
        foreach (var e in mWorld.Entities)
        {
            if (e.IsAlive && e.IsMonster)
            {
                e.Despawn();
            }
        }
    }

    /// <summary>Called once per simulation tick; attempts a batch of random spawns for each category still under its cap.</summary>
    public void Tick()
    {
        if (Peaceful)
        {
            RemoveHostiles();
        }

        if (mWorld.IsNether)
        {
            TickNetherSpawning();
            return;
        }

        if (!Peaceful)
        {
            SpawnerIndex.Tick(mWorld, mRandom);
        }

        int hostileCount = 0;
        int passiveCount = 0;

        foreach (var e in mWorld.Entities)
        {
            if (!e.IsAlive)
                continue;

            if (e.SpawnGroup == SpawnGroup.Hostile)
                hostileCount++;
            else if (e.SpawnGroup == SpawnGroup.Passive)
                passiveCount++;
        }

        DespawnFarMobs();

        int hostileCap = GetHostileCap();
        int passiveCap = GetPassiveCap();

        if (hostileCount >= hostileCap && passiveCount >= passiveCap)
            return;

        RefreshChunkCounts();

        // A random player each tick, so every player on a server gets mobs
        var players = mWorld.Players;
        if (players.Count == 0)
            return;

        var spawnAround = players[mRandom.Next(players.Count)];

        Vector3 playerPos = spawnAround.Position;
        int skylightSubtracted = GetSkylightSubtracted();

        if (hostileCount < hostileCap && !Peaceful)
        {
            for (int i = 0; i < HOSTILE_LOOPS_PER_TICK && hostileCount < hostileCap; i++)
            {
                // The last attempt uses a uniform Y, giving cave mobs a regular chance deep down
                bool uniformY = (i == HOSTILE_LOOPS_PER_TICK - 1);

                if (TrySpawnHostile(playerPos, skylightSubtracted, uniformY))
                    hostileCount++;
            }
        }

        if (passiveCount < passiveCap)
        {
            for (int i = 0; i < PASSIVE_LOOPS_PER_TICK && passiveCount < passiveCap; i++)
            {
                if (TrySpawnPassive(playerPos, skylightSubtracted))
                    passiveCount++;
            }
        }

        TrySpawnWolf(playerPos, skylightSubtracted);
        TrySpawnSquid(playerPos);
        if (!Peaceful)
        {
            TrySpawnSlime(playerPos);
        }
    }

    private void TickNetherSpawning()
    {
        var players = mWorld.Players;
        if (players.Count == 0)
            return;

        DespawnFarMobs();

        if (Peaceful)
            return;

        var target = players[mRandom.Next(players.Count)];
        TrySpawnGhast(target.Position);

        if (mWorld.Entities.Count(e => e.IsAlive && e is ZombiePigman) >= PIGMAN_CAP_PER_PLAYER * players.Count)
            return;

        if (mRandom.Next(10) != 0)
            return;

        RefreshChunkCounts();
        TrySpawnAt(target.Position, 0, requireBright: false, pos => new ZombiePigman(pos));
    }

    private void TrySpawnGhast(Vector3 playerPos)
    {
        if (mWorld.Entities.Count(e => e.IsAlive && e is Ghast) >= GHAST_CAP_PER_PLAYER * mWorld.Players.Count)
            return;

        if (mRandom.Next(40) != 0)
            return;

        int x = (int)playerPos.X + mRandom.Next(-SpawnRadius, SpawnRadius + 1);
        int z = (int)playerPos.Z + mRandom.Next(-SpawnRadius, SpawnRadius + 1);
        int y = mRandom.Next(30, 90);

        // Unloaded chunks read as Air, so they'd pass the pocket check below
        if (mWorld.GetChunk((int)MathF.Floor(x / (float)Chunk.WIDTH), (int)MathF.Floor(z / (float)Chunk.DEPTH)) == null)
            return;

        var at = new Vector3(x + 0.5f, y, z + 0.5f);
        if ((at - playerPos).LengthSquared() < 20f * 20f)
            return;

        for (int dx = -2; dx <= 2; dx++)
        {
            for (int dy = 0; dy <= 4; dy++)
            {
                for (int dz = -2; dz <= 2; dz++)
                {
                    if (!InBounds(x + dx, y + dy, z + dz) || mWorld.GetBlock(x + dx, y + dy, z + dz) != BlockType.Air)
                        return;
                }
            }
        }

        mWorld.AddEntity(new Ghast(at));
    }

    private const int WOLF_CAP_PER_PLAYER = 8;
    private const int SQUID_CAP_PER_PLAYER = 20;
    private const int SLIME_CAP_PER_PLAYER = 8;
    private const int SEA_LEVEL = 64;
    private const int SLIME_MAX_Y = 40;

    private bool TrySpawnWolf(Vector3 playerPos, int skylightSubtracted)
    {
        if (mWorld.Entities.Count(e => e.IsAlive && e is Wolf) >= WOLF_CAP_PER_PLAYER * Math.Max(1, mWorld.Players.Count))
            return false;

        if (mRandom.Next(20) != 0)
            return false;

        return TrySpawnAt(playerPos, skylightSubtracted, requireBright: true, pos => new Wolf(pos));
    }

    private bool TrySpawnSquid(Vector3 playerPos)
    {
        if (mWorld.Entities.Count(e => e.IsAlive && e is Squid) >= SQUID_CAP_PER_PLAYER * Math.Max(1, mWorld.Players.Count))
            return false;

        int x = (int)playerPos.X + mRandom.Next(-SpawnRadius, SpawnRadius + 1);
        int z = (int)playerPos.Z + mRandom.Next(-SpawnRadius, SpawnRadius + 1);
        int y = mRandom.Next(1, SEA_LEVEL);

        if (!InBounds(x, y, z) || mWorld.GetBlock(x, y, z) != BlockType.Water)
            return false;

        var mob = new Squid(new Vector3(x + 0.5f, y, z + 0.5f));
        if (!CanSpawnEntityHere(mob))
            return false;

        mWorld.AddEntity(mob);
        return true;
    }

    private bool TrySpawnSlime(Vector3 playerPos)
    {
        if (mWorld.Entities.Count(e => e.IsAlive && e is Slime) >= SLIME_CAP_PER_PLAYER * Math.Max(1, mWorld.Players.Count))
            return false;

        int x = (int)playerPos.X + mRandom.Next(-SpawnRadius, SpawnRadius + 1);
        int z = (int)playerPos.Z + mRandom.Next(-SpawnRadius, SpawnRadius + 1);
        int y = mRandom.Next(1, SLIME_MAX_Y);

        int chunkX = (int)MathF.Floor(x / (float)Chunk.WIDTH);
        int chunkZ = (int)MathF.Floor(z / (float)Chunk.DEPTH);
        if (!Slime.IsSlimeChunk(mWorld.Seed, chunkX, chunkZ))
            return false;

        if (!InBounds(x, y, z) || !MeetsBlockPlacementRules(x, y, z))
            return false;

        var mob = new Slime(new Vector3(x + 0.5f, y, z + 0.5f), 1 << mRandom.Next(3));
        if (!CanSpawnEntityHere(mob))
            return false;

        mWorld.AddEntity(mob);
        return true;
    }

    /// <summary>The shared outer and inner scatter loop, used by the wolf's roll</summary>
    private bool TrySpawnAt(Vector3 playerPos, int skylightSubtracted, bool requireBright, Func<Vector3, Entity> create)
    {
        int ax = (int)playerPos.X + mRandom.Next(-SpawnRadius, SpawnRadius + 1);
        int az = (int)playerPos.Z + mRandom.Next(-SpawnRadius, SpawnRadius + 1);
        int ay = Math.Clamp((int)playerPos.Y + mRandom.Next(-24, 25), 1, Chunk.HEIGHT - 2);

        for (int outer = 0; outer < OUTER_SCATTER; outer++)
        {
            int x = ax, z = az;
            for (int inner = 0; inner < INNER_SCATTER; inner++)
            {
                x += mRandom.Next(6) - mRandom.Next(6);
                z += mRandom.Next(6) - mRandom.Next(6);

                if (!InBounds(x, ay, z))
                    continue;

                float dx = (x + 0.5f) - playerPos.X;
                float dy = ay - playerPos.Y;
                float dz = (z + 0.5f) - playerPos.Z;
                if (dx * dx + dy * dy + dz * dz <= MIN_PLAYER_DIST_SQ)
                    continue;

                if (!MeetsBlockPlacementRules(x, ay, z))
                    continue;

                int effectiveLight = GetEffectiveLight(x, ay, z, skylightSubtracted);
                if (requireBright && effectiveLight <= 8)
                    continue;

                var mob = create(new Vector3(x + 0.5f, ay, z + 0.5f));
                if (!CanSpawnEntityHere(mob))
                    continue;

                mWorld.AddEntity(mob);
                return true;
            }
        }

        return false;
    }

    /// <summary>Tries one hostile spawn with the outer and inner scatter; returns true when it adds a mob.</summary>
    private bool TrySpawnHostile(Vector3 playerPos, int skylightSubtracted, bool uniformY = false)
    {
        int ax = (int)playerPos.X + mRandom.Next(-SpawnRadius, SpawnRadius + 1);
        int az = (int)playerPos.Z + mRandom.Next(-SpawnRadius, SpawnRadius + 1);
        // The lower of two random draws, biasing hostile spawns toward low ground and caves
        int ay = uniformY
            ? mRandom.Next(1, Chunk.HEIGHT - 2)
            : (int)(Math.Min(mRandom.NextDouble(), mRandom.NextDouble()) * (Chunk.HEIGHT - 3)) + 1;

        if (mRandom.Next(5) == 4)
            return false;

        for (int outer = 0; outer < OUTER_SCATTER; outer++)
        {
            int x = ax, z = az;

            for (int inner = 0; inner < INNER_SCATTER; inner++)
            {
                x += mRandom.Next(6) - mRandom.Next(6);
                z += mRandom.Next(6) - mRandom.Next(6);

                if (!InBounds(x, ay, z))
                    continue;

                float dx = (x + 0.5f) - playerPos.X;
                float dy = ay - playerPos.Y;
                float dz = (z + 0.5f) - playerPos.Z;
                if (dx * dx + dy * dy + dz * dz <= MIN_PLAYER_DIST_SQ)
                    continue;

                if (!MeetsBlockPlacementRules(x, ay, z))
                    continue;

                if (!ChunkHasRoom(x, z, hostile: true))
                    continue;

                if (!PassesHostileLightCheck(mWorld, x, ay, z, skylightSubtracted, mRandom))
                    continue;

                Entity mob = CreateHostile(new Vector3(x + 0.5f, ay, z + 0.5f));
                if (!CanSpawnEntityHere(mob))
                    continue;

                mWorld.AddEntity(mob);
                RecordChunkSpawn(x, z, hostile: true);

                if (mob is Spider && mRandom.Next(100) == 0)
                {
                    var skeleton = new Skeleton(mob.Position);
                    mWorld.AddEntity(skeleton);
                    skeleton.StartRiding(mob);
                }
                return true;
            }
        }

        return false;
    }

    /// <summary>Passive version of TrySpawnHostile: needs bright light instead of darkness.</summary>
    private bool TrySpawnPassive(Vector3 playerPos, int skylightSubtracted)
    {
        int ax = (int)playerPos.X + mRandom.Next(-SpawnRadius, SpawnRadius + 1);
        int az = (int)playerPos.Z + mRandom.Next(-SpawnRadius, SpawnRadius + 1);

        // Around the player's height, since a uniform Y wastes most attempts on open air
        int ay = Math.Clamp((int)playerPos.Y + mRandom.Next(-24, 25), 1, Chunk.HEIGHT - 2);

        for (int outer = 0; outer < OUTER_SCATTER; outer++)
        {
            int x = ax, z = az;

            for (int inner = 0; inner < INNER_SCATTER; inner++)
            {
                x += mRandom.Next(6) - mRandom.Next(6);
                z += mRandom.Next(6) - mRandom.Next(6);

                if (!InBounds(x, ay, z))
                    continue;

                float dx = (x + 0.5f) - playerPos.X;
                float dy = ay - playerPos.Y;
                float dz = (z + 0.5f) - playerPos.Z;
                if (dx * dx + dy * dy + dz * dz <= MIN_PLAYER_DIST_SQ)
                    continue;

                if (!MeetsBlockPlacementRules(x, ay, z))
                    continue;

                if (!ChunkHasRoom(x, z, hostile: false))
                    continue;

                int effectiveLight = GetEffectiveLight(x, ay, z, skylightSubtracted);
                if (effectiveLight <= 8)
                    continue;

                Entity mob = CreatePassive(new Vector3(x + 0.5f, ay, z + 0.5f));
                if (!CanSpawnEntityHere(mob))
                    continue;

                mWorld.AddEntity(mob);
                RecordChunkSpawn(x, z, hostile: false);
                return true;
            }
        }

        return false;
    }

    internal static int GetSkylightSubtracted() =>
        DayCycle.SkyDarkening(GameContext.Current.TimeOfDay,
            rain: WeatherSystem.IsStorming ? 1f : 0f,
            thunder: WeatherSystem.State == WeatherState.Thunder ? 1f : 0f);

    internal static bool IsDaytime() => GetSkylightSubtracted() < 4;

    internal static bool PassesHostileLightCheck(World world, int x, int y, int z, int skylightSubtracted, Random rng)
    {
        if (world.GetSkyLight(x, y, z) > rng.Next(32))
            return false;

        if (WeatherSystem.State == WeatherState.Thunder)
            skylightSubtracted = 10;

        return GetEffectiveLight(world, x, y, z, skylightSubtracted) <= rng.Next(8);
    }

    private int GetEffectiveLight(int x, int y, int z, int skylightSubtracted) =>
        GetEffectiveLight(mWorld, x, y, z, skylightSubtracted);

    internal static int GetEffectiveLight(World world, int x, int y, int z, int skylightSubtracted)
    {
        int skyLight = world.GetSkyLight(x, y, z);
        int blockLight = world.GetBlockLight(x, y, z);

        return Math.Max(0, Math.Max(blockLight, skyLight - skylightSubtracted));
    }

    private int GetHostileCap() => HOSTILE_CAP_PER_PLAYER * Math.Max(1, mWorld.Players.Count);

    private int GetPassiveCap() => PASSIVE_CAP_PER_PLAYER * Math.Max(1, mWorld.Players.Count);

    /// <summary>Only Y is bounded; unloaded columns read as air and fail placement anyway</summary>
    private bool InBounds(int x, int y, int z) => y >= 1 && y < Chunk.HEIGHT - 2;

    private bool MeetsBlockPlacementRules(int x, int y, int z)
    {
        var at = mWorld.GetBlock(x, y, z);
        var above = mWorld.GetBlock(x, y + 1, z);
        var below = mWorld.GetBlock(x, y - 1, z);

        if (at != BlockType.Air && at != BlockType.SnowLayer)
            return false;

        if (above != BlockType.Air && above != BlockType.SnowLayer)
            return false;

        if (!BlockRegistry.IsSolid(below))
            return false;

        if (below == BlockType.Water || below == BlockType.Lava)
            return false;

        if (at == BlockType.Water || at == BlockType.Lava)
            return false;

        if (above == BlockType.Water || above == BlockType.Lava)
            return false;

        return true;
    }

    private bool CanSpawnEntityHere(Entity e)
    {
        Aabb box = e.GetBoundingBox();

        if (!IsAabbClearOfSolids(box))
            return false;

        foreach (var other in mWorld.Entities)
        {
            if (!other.IsAlive || ReferenceEquals(other, e))
                continue;

            if (other.GetBoundingBox().Intersects(box))
                return false;
        }

        int fx = (int)MathF.Floor(e.Position.X);
        int fy = (int)MathF.Floor(e.Position.Y);
        int fz = (int)MathF.Floor(e.Position.Z);
        var foot = mWorld.GetBlock(fx, fy, fz);

        return foot != BlockType.Water && foot != BlockType.Lava;
    }

    private bool IsAabbClearOfSolids(Aabb box)
    {
        for (int x = (int)MathF.Floor(box.Min.X); x <= (int)MathF.Floor(box.Max.X); x++)
        {
            for (int y = (int)MathF.Floor(box.Min.Y); y <= (int)MathF.Floor(box.Max.Y); y++)
            {
                for (int z = (int)MathF.Floor(box.Min.Z); z <= (int)MathF.Floor(box.Max.Z); z++)
                {
                    if (!InBounds(x, Math.Clamp(y, 1, Chunk.HEIGHT - 2), z))
                        continue;

                    var bt = mWorld.GetBlock(x, y, z);
                    if (bt == BlockType.Air || !BlockRegistry.IsSolid(bt))
                        continue;

                    if (Aabb.BlockAabb(x, y, z).Intersects(box))
                        return false;
                }
            }
        }

        return true;
    }

    private Entity CreateHostile(Vector3 pos) =>
        mRandom.Next(4) switch
        {
            0 => new Skeleton(pos),
            1 => new Stalker(pos),
            2 => new Spider(pos),
            _ => new Zombie(pos),
        };

    private Entity CreatePassive(Vector3 pos) =>
        mRandom.Next(4) switch
        {
            0 => new Pig(pos),
            1 => new Sheep(pos),
            2 => new Cow(pos),
            _ => new Chicken(pos),
        };
}