using DCI.Terrain.Blocks;

namespace DCI.Terrain.Infinite;

/// <summary>Stamps JSON prefabs into chunks, checking all 9 neighbours so border crossing structures come out whole.</summary>
public sealed class StructureScatterer
{
    private const int SEA_LEVEL = 64;

    private const int HOST_RADIUS_CHUNKS = 1;

    /// <summary>Divides the common surface structures' chances; raise it to make them rarer (3 gives about one per 400 chunks)</summary>
    private const double SURFACE_RARITY = 3.0;

    private const int MAX_GROUND_SLOPE = 3;

    /// <summary>Big oaks only grow above this: nearer sea level the surface may be sand or gravel, which neighbours can't predict</summary>
    private const int MIN_TREE_GROUND = SEA_LEVEL + 5;

    private const int BIG_OAK_HEADROOM = 17;

    private enum Placement
    {
        Surface,
        Underground
    }

    private sealed class Def
    {
        public required Structure Structure;
        public required Placement Placement;

        public required double Chance;

        public int SinkY;

        public BlockType RandomFrom, RandomTo;

        public double RandomChance;

        public Func<BlockType, Random, byte>? MetadataFor;

        public bool HasWallsOnlyInSolid;

        public BlockType Foundation = BlockType.Air;

        public BiomeType[]? Biomes;

        public bool Rotates = true;
    }

    private readonly int mSeed;
    private readonly Func<int, int, int> mHeightAt;
    private readonly Func<int, int, BiomeType> mBiomeAt;
    private readonly List<Def> mDefs = new();
    private readonly Def? mSpawnHouse;

    /// <param name="heightAt">Surface height for a column, from noise alone since the host chunk may not be loaded.</param>
    /// <param name="biomeAt">Biome for a column, also from the seed alone, so every neighbour agrees.</param>
    public StructureScatterer(int seed, Func<int, int, int> heightAt, Func<int, int, BiomeType> biomeAt)
    {
        mSeed = seed;
        mHeightAt = heightAt;
        mBiomeAt = biomeAt;

        // Loaded once up front: StructureLoader's cache is a plain Dictionary and generation runs on several worker threads at once
        var loader = new StructureLoader();

        mSpawnHouse = TryLoad(loader, "SpawnHouse.json", Placement.Surface, chance: 0, sinkY: 1);
        if (mSpawnHouse != null)
            mSpawnHouse.Rotates = false;

        var tower = TryLoad(loader, "tower.json", Placement.Surface, chance: 0.009 / SURFACE_RARITY);
        if (tower != null)
        {
            tower.Foundation = BlockType.CobbleStone;
            tower.Biomes = [BiomeType.Rainforest, BiomeType.Swampland, BiomeType.SeasonalForest, BiomeType.Forest,
                BiomeType.Savanna, BiomeType.Shrubland, BiomeType.Taiga, BiomeType.Plains, BiomeType.Tundra];
        }
        Add(tower);

        // Not divided: deserts only already makes it the rarest
        var pyramid = TryLoad(loader, "pyramid.json", Placement.Surface, chance: 0.008);
        if (pyramid != null)
        {
            pyramid.Foundation = BlockType.Sandstone;
            pyramid.Biomes = [BiomeType.Desert];
        }
        Add(pyramid);

        var obelisk = TryLoad(loader, "obelisk.json", Placement.Surface, chance: 0.009 / SURFACE_RARITY, sinkY: 1);
        if (obelisk != null)
        {
            obelisk.Foundation = BlockType.CobbleStone;
            obelisk.Biomes = [BiomeType.Desert, BiomeType.Plains, BiomeType.Savanna];
        }
        Add(obelisk);

        var fountain = TryLoad(loader, "fountain.json", Placement.Surface, chance: 0.008 / SURFACE_RARITY, sinkY: 2);
        if (fountain != null)
            fountain.Biomes = [BiomeType.Plains, BiomeType.Forest, BiomeType.SeasonalForest, BiomeType.Shrubland];
        Add(fountain);

        // Most tries fail the cave check, so the chance is high (tune by counting dungeons over a few hundred chunks)
        var dungeon = TryLoad(loader, "dungeon.json", Placement.Underground, chance: 0.25);
        if (dungeon != null)
        {
            dungeon.RandomFrom = BlockType.CobbleStone;
            dungeon.RandomTo = BlockType.MossyCobblestone;
            dungeon.RandomChance = 0.5;
            dungeon.HasWallsOnlyInSolid = true;
            dungeon.MetadataFor = (type, rng) => type switch
            {
                BlockType.MobSpawner => rng.Next(4) switch { 0 => 1, 3 => 2, _ => 0 },
                BlockType.Chest => (byte)(rng.Next(4) | DungeonLoot.UNLOOTED_BIT),
                _ => 0,
            };
        }

        Add(dungeon);
    }

    private void Add(Def? def)
    {
        if (def != null)
        {
            mDefs.Add(def);
        }
    }

    private static Def? TryLoad(StructureLoader loader, string file, Placement placement, double chance, int sinkY = 0)
    {
        try
        {
            return new Def()
            {
                Structure = loader.Load(file),
                Placement = placement,
                Chance = chance,
                SinkY = sinkY,
            };
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Structures] Could not load {file}: {ex.Message}");
            return null;
        }
    }

    public void ScatterInto(Chunk chunk, int chunkX, int chunkZ)
    {
        // Trees first, so a prefab stamped afterwards replaces any leaves in its way
        for (int dx = -HOST_RADIUS_CHUNKS; dx <= HOST_RADIUS_CHUNKS; dx++)
        {
            for (int dz = -HOST_RADIUS_CHUNKS; dz <= HOST_RADIUS_CHUNKS; dz++)
            {
                StampBigOaks(chunk, chunkX, chunkZ, chunkX + dx, chunkZ + dz);
            }
        }

        for (int dx = -HOST_RADIUS_CHUNKS; dx <= HOST_RADIUS_CHUNKS; dx++)
        {
            for (int dz = -HOST_RADIUS_CHUNKS; dz <= HOST_RADIUS_CHUNKS; dz++)
            {
                StampHost(chunk, chunkX, chunkZ, chunkX + dx, chunkZ + dz);
            }
        }
    }

    private void StampHost(Chunk target, int targetX, int targetZ, int hostX, int hostZ)
    {
        // Seeded by the host chunk only, so every neighbour draws the same numbers in the same order
        var rng = new Random(HostSeed(mSeed, hostX, hostZ));

        var def = Pick(hostX, hostZ, rng);
        if (def == null)
            return;

        // Drawn at a fixed point, right after Pick, so every chunk the structure touches turns it the same way
        var orient = new Orientation(rng.Next(4), rng.Next(2) == 1);
        if (!def.Rotates)
            orient = default;

        if (def.Placement == Placement.Underground)
        {
            // Kept inside the host, so only the host stamps it and it can read its own caves
            if (targetX != hostX || targetZ != hostZ)
                return;

            var (sizeX, sizeZ) = orient.Size(def.Structure);
            int lx = rng.Next(Chunk.WIDTH - sizeX + 1), lz = rng.Next(Chunk.DEPTH - sizeZ + 1);
            int ox = hostX * Chunk.WIDTH + lx, oz = hostZ * Chunk.DEPTH + lz;

            if (TryFindOriginY(def, orient, ox, oz, rng, out int oy) && CaveReaches(target, def, orient, lx, oy, lz))
            {
                Stamp(target, targetX, targetZ, def, orient, ox, oy, oz, rng);
            }
            return;
        }

        // The spawn house is pinned a few blocks off the origin column, so spawn still lands on bare ground
        int originX = def == mSpawnHouse ? 2 : hostX * Chunk.WIDTH + rng.Next(Chunk.WIDTH);
        int originZ = def == mSpawnHouse ? 2 : hostZ * Chunk.DEPTH + rng.Next(Chunk.DEPTH);

        if (!TryFindOriginY(def, orient, originX, originZ, rng, out int originY))
            return;

        Stamp(target, targetX, targetZ, def, orient, originX, originY, originZ, rng);
    }

    /// <summary>The spawn chunk always gets the house, clear of the x=0,z=0 column the spawn search uses (or the player lands on its roof)</summary>
    private Def? Pick(int hostX, int hostZ, Random rng)
    {
        if (hostX == 0 && hostZ == 0 && mSpawnHouse != null)
            return mSpawnHouse;

        double roll = rng.NextDouble(), cumulative = 0;
        foreach (var def in mDefs)
        {
            cumulative += def.Chance;
            if (roll < cumulative)
                return def;
        }

        return null;
    }

    private bool TryFindOriginY(Def def, Orientation orient, int originX, int originZ, Random rng, out int originY)
    {
        originY = 0;

        var s = def.Structure;

        // From the seed alone, so every chunk agrees whether the structure exists
        if (def.Biomes != null && Array.IndexOf(def.Biomes, mBiomeAt(originX, originZ)) < 0)
            return false;

        // Nothing generates under water; exactly sea level is dry beach
        int ground = mHeightAt(originX, originZ);
        if (ground < SEA_LEVEL)
            return false;

        if (def.Placement == Placement.Underground)
        {
            int top = 40 - s.SizeY;
            if (top < 10)
                return false;

            originY = rng.Next(10, top + 1);
            return true;
        }

        // Samples the whole turned footprint, since a spike or pit inside wouldn't show at the corners
        var (sizeX, sizeZ) = orient.Size(s);
        int min = ground, max = ground;
        for (int dx = 0; dx < sizeX; dx++)
        {
            for (int dz = 0; dz < sizeZ; dz++)
            {
                int h = mHeightAt(originX + dx, originZ + dz);
                min = Math.Min(min, h);
                max = Math.Max(max, h);
            }
        }

        if (max - min > MAX_GROUND_SLOPE)
            return false;

        // With a foundation to fill the low side, it stands on the highest ground so nothing is buried
        originY = (def.Foundation == BlockType.Air ? min : max) - def.SinkY;
        return originY >= 1 && originY + s.SizeY < Chunk.HEIGHT;
    }

    private void Stamp(Chunk target, int targetX, int targetZ, Def def, Orientation orient,
        int originX, int originY, int originZ, Random rng)
    {
        int baseX = targetX * Chunk.WIDTH, baseZ = targetZ * Chunk.DEPTH;
        var s = def.Structure;

        foreach (var block in s.Blocks)
        {
            var type = block.Block;

            // Weathering and metadata are drawn before the clip test so every chunk the structure touches agrees
            if (def.RandomChance > 0 && type == def.RandomFrom && rng.NextDouble() < def.RandomChance)
                type = def.RandomTo;

            byte meta = orient.Meta(type, def.MetadataFor?.Invoke(type, rng) ?? block.Metadata);

            var (ox, oz) = orient.Apply(block.X, block.Z, s.SizeX, s.SizeZ);
            int lx = originX + ox - baseX;
            int lz = originZ + oz - baseZ;
            int y = originY + block.Y;

            if (lx < 0 || lx >= Chunk.WIDTH || lz < 0 || lz >= Chunk.DEPTH || y < 1 || y >= Chunk.HEIGHT)
                continue;

            bool isWall = type == def.RandomFrom || type == def.RandomTo;
            if (def.HasWallsOnlyInSolid && isWall && target.GetBlock(lx, y, lz) == BlockType.Air)
                continue;

            target.SetBlockGenerating(lx, y, lz, type);
            if (meta != 0)
            {
                target.SetMetadataGenerating(lx, y, lz, meta);
            }
        }

        if (def.Foundation != BlockType.Air)
        {
            FillFoundation(target, baseX, baseZ, def, orient, originX, originY, originZ);
        }
    }

    private void FillFoundation(Chunk target, int baseX, int baseZ, Def def, Orientation orient,
        int originX, int originY, int originZ)
    {
        var s = def.Structure;
        foreach (var block in s.Blocks)
        {
            if (block.Y != 0 || !BlockRegistry.IsSolid(block.Block))
                continue;

            var (ox, oz) = orient.Apply(block.X, block.Z, s.SizeX, s.SizeZ);
            int lx = originX + ox - baseX, lz = originZ + oz - baseZ;
            if (lx < 0 || lx >= Chunk.WIDTH || lz < 0 || lz >= Chunk.DEPTH)
                continue;

            // The noise height, not this chunk's blocks, so both chunks under a border spanning foundation agree
            int ground = mHeightAt(originX + ox, originZ + oz);
            for (int y = originY - 1; y > ground && y >= 1; y--)
            {
                target.SetBlockGenerating(lx, y, lz, def.Foundation);
            }
        }
    }

    private static double BigOakChance(BiomeType biome) => biome switch
    {
        BiomeType.Rainforest => 1.0 / 6,
        BiomeType.Forest => 4.0 / 5 * (1.0 / 6), // 1 in 5 is birch first
        BiomeType.Taiga or BiomeType.Desert or BiomeType.IceDesert or BiomeType.Tundra => 0,
        _ => 0.05,
    };

    private void StampBigOaks(Chunk target, int targetX, int targetZ, int hostX, int hostZ)
    {
        // A different salt from StampHost's, so trees never change which structures a chunk gets
        var rng = new Random(HostSeed(mSeed ^ 0x6B1A7EE5, hostX, hostZ));
        var biome = mBiomeAt(hostX * Chunk.WIDTH + 8, hostZ * Chunk.DEPTH + 8);
        int slots = BiomeRegistry.Get(biome).TreesPerChunk;
        double chance = BigOakChance(biome);
        // Each host has its own random, so skipping a whole host can't put the others out of step
        if (chance <= 0 || slots == 0)
            return;

        int minX = targetX * Chunk.WIDTH - BigOakTree.MAX_REACH,
            maxX = (targetX + 1) * Chunk.WIDTH - 1 + BigOakTree.MAX_REACH;
        int minZ = targetZ * Chunk.DEPTH - BigOakTree.MAX_REACH,
            maxZ = (targetZ + 1) * Chunk.DEPTH - 1 + BigOakTree.MAX_REACH;
        SliceCanvas? canvas = null;

        for (int i = 0; i < slots; i++)
        {
            // Always the same draws in the same order, used or not, so every neighbour stays in step
            bool big = rng.NextDouble() < chance;
            int x = hostX * Chunk.WIDTH + rng.Next(Chunk.WIDTH);
            int z = hostZ * Chunk.DEPTH + rng.Next(Chunk.DEPTH);
            int treeSeed = rng.Next();
            // A trunk further than MAX_REACH from this chunk can't put a block in it
            if (!big || x < minX || x > maxX || z < minZ || z > maxZ)
                continue;

            int ground = mHeightAt(x, z);
            if (ground < MIN_TREE_GROUND || ground + BIG_OAK_HEADROOM >= Chunk.HEIGHT
                                         || BiomeRegistry.Get(mBiomeAt(x, z)).SurfaceBlock != BlockType.Grass)
                continue;

            canvas ??= new SliceCanvas(target, targetX * Chunk.WIDTH, targetZ * Chunk.DEPTH);
            new BigOakTree(canvas, new Random(treeSeed), checkSpace: false).Grow(x, ground + 1, z);
        }
    }

    /// <summary>Every block a big oak would place here, in world coordinates; anything outside this chunk is dropped</summary>
    private sealed class SliceCanvas(Chunk chunk, int originX, int originZ) : ITreeCanvas
    {
        public BlockType Get(int x, int y, int z)
        {
            int lx = x - originX, lz = z - originZ;
            return lx is >= 0 and < Chunk.WIDTH && lz is >= 0 and < Chunk.DEPTH && y is >= 0 and < Chunk.HEIGHT
                ? chunk.GetBlock(lx, y, lz)
                : BlockType.Air;
        }

        public void Set(int x, int y, int z, BlockType block, byte metadata)
        {
            int lx = x - originX, lz = z - originZ;
            if (lx is < 0 or >= Chunk.WIDTH || lz is < 0 or >= Chunk.DEPTH || y is < 0 or >= Chunk.HEIGHT)
                return;

            chunk.SetBlockGenerating(lx, y, lz, block);
            chunk.SetMetadataGenerating(lx, y, lz, metadata);
        }
    }

    /// <summary>Seed from fixed arithmetic rather than HashCode.Combine, so structures match across runs</summary>
    private static int HostSeed(int seed, int chunkX, int chunkZ)
    {
        unchecked
        {
            int h = seed ^ 0x5F3A7C1D;
            h = h * 31 + chunkX * (int)0x9E3779B1;
            h = h * 31 + chunkZ * (int)0x85EBCA6B;
            h ^= h >> 15;
            h *= (int)0xC2B2AE35;
            h ^= h >> 13;
            return h;
        }
    }

    private static bool CaveReaches(Chunk c, Def def, Orientation orient, int lx, int y, int lz)
    {
        var s = def.Structure;
        int openings = 0;

        foreach (var b in s.Blocks)
        {
            // Turned the same way Stamp will turn it
            var (bx, bz) = orient.Apply(b.X, b.Z, s.SizeX, s.SizeZ);
            var here = c.GetBlock(lx + bx, y + b.Y, lz + bz);

            if (b.Y == 0 || b.Y == s.SizeY - 1)
            {
                if (!BlockRegistry.IsSolid(here))
                    return false;
            }
            else if (b.Y == 1 && b.Block == def.RandomFrom && here == BlockType.Air
                     && c.GetBlock(lx + bx, y + 2, lz + bz) == BlockType.Air)
            {
                openings++;
            }
        }

        return openings is >= 1 and <= 5;
    }

    /// <summary>One placement's orientation: quarter turns clockwise seen from above, after an optional east west mirror</summary>
    private readonly record struct Orientation(int Turns, bool Mirror)
    {
        public (int X, int Z) Apply(int x, int z, int sizeX, int sizeZ)
        {
            if (Mirror)
                x = sizeX - 1 - x;
            for (int i = 0; i < Turns; i++)
            {
                (x, z) = (sizeZ - 1 - z, x);
                (sizeX, sizeZ) = (sizeZ, sizeX);
            }

            return (x, z);
        }
        
        public (int X, int Z) Size(Structure s) => Turns % 2 == 0 ? (s.SizeX, s.SizeZ) : (s.SizeZ, s.SizeX);
        
        public byte Meta(BlockType type, byte meta)
        {
            if (type is not (BlockType.Chest or BlockType.Furnace or BlockType.FurnaceLit or BlockType.Pumpkin or BlockType.JackOLantern))
                return meta;

            int dir = meta & 3;
            if (Mirror)
                dir = dir switch { 2 => 3, 3 => 2, _ => dir };
            for (int i = 0; i < Turns; i++)
            {
                dir = dir switch { 0 => 2, 2 => 1, 1 => 3, _ => 0 };   // N -> E -> S -> W -> N
            }

            return (byte)((meta & ~3) | dir);
        }
    }
}