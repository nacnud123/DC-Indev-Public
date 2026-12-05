using System.Runtime.CompilerServices;
using DCI.Core;
using DCI.Terrain.Blocks;
using DCI.Terrain.Blocks.Voltite;

namespace DCI.Terrain;

public static class SpawnerIndex
{
    private sealed class ChunkEntry
    {
        public readonly List<Vector3i> Spawners = new();
    }

    private static readonly ConditionalWeakTable<Chunk, ChunkEntry> Entries = new();
    private static readonly Dictionary<Vector3i, int> Cooldown = new();

    private const int ACTIVATE_RANGE = 16;
    private const int NEARBY_CAP = 6;
    private const int FIRST_DELAY_TICKS = 20;
    
    public static IReadOnlyList<Vector3i> In(Chunk chunk) => Entry(chunk).Spawners;

    public static void Add(World world, Vector3i pos)
    {
        if (world.GetChunk(pos.X >> 4, pos.Z >> 4) is { } chunk && !Entry(chunk).Spawners.Contains(pos))
        {
            Entry(chunk).Spawners.Add(pos);
        }
    }

    public static void Remove(World world, Vector3i pos)
    {
        if (world.GetChunk(pos.X >> 4, pos.Z >> 4) is { } chunk)
        {
            Entry(chunk).Spawners.Remove(pos);
        }

        Cooldown.Remove(pos);
    }

    private static ChunkEntry Entry(Chunk chunk)
    {
        if (Entries.TryGetValue(chunk, out var existing))
            return existing;

        var entry = new ChunkEntry();
        Entries.Add(chunk, entry);

        for (int x = 0; x < Chunk.WIDTH; x++)
        {
            for (int z = 0; z < Chunk.DEPTH; z++)
            {
                for (int y = 0; y < Chunk.HEIGHT; y++)
                {
                    if (chunk.GetBlock(x, y, z) == BlockType.MobSpawner)
                    {
                        entry.Spawners.Add(new Vector3i(chunk.ChunkX * Chunk.WIDTH + x, y,
                            chunk.ChunkZ * Chunk.DEPTH + z));
                    }
                }
            }
        }

        return entry;
    }

    public static void Tick(World world, Random rng)
    {
        foreach (var chunk in world.LoadedChunks)
        {
            if (!chunk.IsLoaded)
                continue;

            foreach (var pos in Entry(chunk).Spawners.ToArray())
            {
                TickOne(world, pos, rng);
            }
        }
    }

    private static void TickOne(World world, Vector3i pos, Random rng)
    {
        if (world.GetBlock(pos.X, pos.Y, pos.Z) != BlockType.MobSpawner)
        {
            Cooldown.Remove(pos);
            return;
        }

        var center = new Vector3(pos.X + .5f, pos.Y + .5f, pos.Z + .5f);
        var near = world.NearestPlayerTo(center);
        if (near == null || (near.Position - center).LengthSquared() > ACTIVATE_RANGE * ACTIVATE_RANGE)
            return;

        int wait = Cooldown.TryGetValue(pos, out var w) ? w - 1 : FIRST_DELAY_TICKS;

        if (wait > 0)
        {
            Cooldown[pos] = wait;
            return;
        }

        Cooldown[pos] = rng.Next(200, 800);

        int kind = Math.Clamp(world.GetMetadata(pos.X, pos.Y, pos.Z), 0, BlockMobSpawner.Kinds.Length - 1);
        int skylightSubtracted = MobSpawner.GetSkylightSubtracted();
        int spawned = 0;

        for (int i = 0; i < 4; i++)
        {
            if (CountNearby(world, center, kind) >= NEARBY_CAP)
                break;

            var at = new Vector3(pos.X + .5f + (rng.NextSingle() - rng.NextSingle()) * 4f, pos.Y + rng.Next(-1, 2),
                pos.Z + .5f + (rng.NextSingle() - rng.NextSingle()) * 4f);

            int bx = (int)MathF.Floor(at.X), by = (int)MathF.Floor(at.Y), bz = (int)MathF.Floor(at.Z);

            if (world.GetBlock(bx, by, bz) != BlockType.Air || world.GetBlock(bx, by + 1, bz) != BlockType.Air)
                continue;

            // Same darkness roll as natural monster spawns: any light can fail it, light 8+ always does
            if (BlockMobSpawner.Kinds[kind].NeedsDark &&
                !MobSpawner.PassesHostileLightCheck(world, bx, by, bz, skylightSubtracted, rng))
                continue;
            world.AddEntity(BlockMobSpawner.Kinds[kind].Make(at));
            spawned++;
        }
    }

    private static int CountNearby(World world, Vector3 centre, int kind)
    {
        var probe = BlockMobSpawner.Kinds[kind].Make(Vector3.Zero);
        var type = probe.GetType();
        probe.Dispose();

        int n = 0;
        foreach (var e in world.Entities)
        {
            if (e.IsAlive && e.GetType() == type && (e.Position - centre).LengthSquared() < 8f * 8f)
                n++;
        }

        return n;
    }
}