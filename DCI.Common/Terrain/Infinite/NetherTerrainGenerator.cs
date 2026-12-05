namespace DCI.Terrain.Infinite;

/// <summary>The Nether: one cave system between bedrock floor and roof, with a lava sea and decorations.</summary>
public sealed class NetherTerrainGenerator : IChunkGenerator
{
    public const int LAVA_LEVEL = 31;

    private const int H = Chunk.HEIGHT;

    private const int CELL_XZ = 4, CELL_Y = 8;
    private const int LAT_XZ = Chunk.WIDTH / CELL_XZ + 1;
    private const int LAT_Y = H / CELL_Y + 1;

    private const float TERRAIN_FREQ = 1f / 48f;
    private const int TERRAIN_OCTAVES = 6;
    private const double Y_STRETCH = 1.8;
    private const float SELECTOR_FREQ = 1f / 100f;
    private const double NOISE_AMP = 2.2;
    private const double SHELF_AMP = 0.12, SHELF_PERIOD = 44.0;
    private const double TOP_START = 100, TOP_AMP = 3.0;
    private const double BOTTOM_START = 8, BOTTOM_AMP = 0.8;
    private const double CAVERN_LOW = 26, CAVERN_HIGH = 104, CAVERN_AMP = 0.35;

    private const int SHORE_TOP = LAVA_LEVEL + 8, TERRACE_LOW = 56, TERRACE_HIGH = 70;

    private readonly int mSeed;
    private readonly FastNoiseLite mNoiseA, mNoiseB, mSelector, mSoulSand, mGravel, mDepth;

    public NetherTerrainGenerator(int seed)
    {
        mSeed = seed;
        mNoiseA = MakeNoise(seed, TERRAIN_OCTAVES, TERRAIN_FREQ);
        mNoiseB = MakeNoise(seed + 1, TERRAIN_OCTAVES, TERRAIN_FREQ);
        mSelector = MakeNoise(seed + 2, 3, SELECTOR_FREQ);
        mSoulSand = MakeNoise(seed + 3, 3, 1f / 24f);
        mGravel = MakeNoise(seed + 4, 3, 1f / 24f);
        mDepth = MakeNoise(seed + 5, 2, 1f / 12f);
    }

    private static FastNoiseLite MakeNoise(int seed, int octaves, float frequency)
    {
        var fn = new FastNoiseLite(seed);
        fn.SetNoiseType(FastNoiseLite.NoiseType.Perlin);
        fn.SetFractalType(FastNoiseLite.FractalType.FBm);
        fn.SetFractalOctaves(octaves);
        fn.SetFrequency(frequency);
        return fn;
    }

    private static int Idx(int x, int y, int z) => (x * H + y) * Chunk.DEPTH + z;

    public void Generate(Chunk chunk, int chunkX, int chunkZ)
    {
        var blocks = new BlockType[Chunk.WIDTH * H * Chunk.DEPTH];

        FillTerrain(blocks, chunkX, chunkZ);
        PaintSurface(blocks, chunkX, chunkZ);
        PlaceBedrock(blocks, chunkX, chunkZ);
        var lavaFalls = PlaceFeatures(blocks, chunkX, chunkZ);

        for (int x = 0; x < Chunk.WIDTH; x++)
        {
            for (int y = 0; y < H; y++)
            {
                for (int z = 0; z < Chunk.DEPTH; z++)
                {
                    var type = blocks[Idx(x, y, z)];
                    if (type != BlockType.Air)
                    {
                        chunk.SetBlockGenerating(x, y, z, type);
                    }
                }
            }
        }

        // Lava falls are sources set into walls; tick them once the chunk is live so they actually pour
        if (lavaFalls.Count > 0)
        {
            chunk.PendingBlockTicks ??= new();
            foreach (var (x, y, z) in lavaFalls)
                chunk.PendingBlockTicks.Add(new Vector3i(chunkX * Chunk.WIDTH + x, y, chunkZ * Chunk.DEPTH + z));
        }

        BuildBiomeCaches(chunk, chunkX, chunkZ);
    }

    private double Density(double x, double y, double z)
    {
        double yStretched = y * Y_STRETCH;
        double a = mNoiseA.GetNoise(x, yStretched, z);
        double b = mNoiseB.GetNoise(x, yStretched, z);
        double sel = mSelector.GetNoise(x, y, z);

        double t = Math.Clamp(sel * 2.5 + 0.5, 0.0, 1.0);
        double d = (a + (b - a) * t) * NOISE_AMP;

        d += SHELF_AMP * Math.Cos(y * (2.0 * Math.PI / SHELF_PERIOD));

        double top = Math.Max((y - TOP_START) / (H - 1 - TOP_START), 0.0);
        d += TOP_AMP * top * top;

        double bottom = Math.Max((BOTTOM_START - y) / BOTTOM_START, 0.0);
        d += BOTTOM_AMP * bottom;

        double u = Math.Clamp((y - CAVERN_LOW) / (CAVERN_HIGH - CAVERN_LOW), 0.0, 1.0);
        d -= CAVERN_AMP * Math.Sin(Math.PI * u);

        return d;
    }

    private void FillTerrain(BlockType[] blocks, int chunkX, int chunkZ)
    {
        var lattice = new double[LAT_XZ, LAT_Y, LAT_XZ];
        for (int i = 0; i < LAT_XZ; i++)
        {
            for (int j = 0; j < LAT_Y; j++)
            {
                for (int k = 0; k < LAT_XZ; k++)
                {
                    lattice[i, j, k] = Density(chunkX * Chunk.WIDTH + i * CELL_XZ, j * CELL_Y, chunkZ * Chunk.DEPTH + k * CELL_XZ);
                }
            }
        }

        for (int x = 0; x < Chunk.WIDTH; x++)
        {
            int x0 = x / CELL_XZ, x1 = x0 + 1;
            double fx = (x % CELL_XZ) / (double)CELL_XZ;

            for (int z = 0; z < Chunk.DEPTH; z++)
            {
                int z0 = z / CELL_XZ, z1 = z0 + 1;
                double fz = (z % CELL_XZ) / (double)CELL_XZ;

                for (int y = 0; y < H; y++)
                {
                    int y0 = y / CELL_Y, y1 = y0 + 1;
                    double fy = (y % CELL_Y) / (double)CELL_Y;

                    double c00 = Lerp(lattice[x0, y0, z0], lattice[x1, y0, z0], fx);
                    double c10 = Lerp(lattice[x0, y1, z0], lattice[x1, y1, z0], fx);
                    double c01 = Lerp(lattice[x0, y0, z1], lattice[x1, y0, z1], fx);
                    double c11 = Lerp(lattice[x0, y1, z1], lattice[x1, y1, z1], fx);
                    double density = Lerp(Lerp(c00, c10, fy), Lerp(c01, c11, fy), fz);

                    BlockType type;
                    if (density > 0) type = BlockType.Emberstone;
                    else type = y <= LAVA_LEVEL ? BlockType.Lava : BlockType.Air;

                    blocks[Idx(x, y, z)] = type;
                }
            }
        }
    }

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    private void PaintSurface(BlockType[] blocks, int chunkX, int chunkZ)
    {
        for (int x = 0; x < Chunk.WIDTH; x++)
        {
            for (int z = 0; z < Chunk.DEPTH; z++)
            {
                double wx = chunkX * Chunk.WIDTH + x, wz = chunkZ * Chunk.DEPTH + z;

                BlockType top;
                if (mSoulSand.GetNoise(wx, wz) > 0.02) top = BlockType.MireSand;
                else if (mGravel.GetNoise(wx, wz) > 0.06) top = BlockType.Gravel;
                else continue;

                int depth = Math.Clamp((int)(2 + mDepth.GetNoise(wx, wz) * 6), 1, 4);

                int run = -1;
                for (int y = H - 2; y > LAVA_LEVEL; y--)
                {
                    var block = blocks[Idx(x, y, z)];
                    if (block == BlockType.Air)
                    {
                        run = -1;
                        continue;
                    }

                    if (block != BlockType.Emberstone)
                        continue;

                    if (run == -1)
                    {
                        bool inBand = (y >= LAVA_LEVEL + 1 && y <= SHORE_TOP) || (y >= TERRACE_LOW && y <= TERRACE_HIGH);
                        run = inBand ? depth : 0;
                    }

                    if (run > 0)
                    {
                        blocks[Idx(x, y, z)] = top;
                        run--;
                    }
                }
            }
        }
    }

    private void PlaceBedrock(BlockType[] blocks, int chunkX, int chunkZ)
    {
        var rng = new NetherRng(NetherRng.ChunkSeed(mSeed, chunkX, chunkZ, 0xBED));
        for (int x = 0; x < Chunk.WIDTH; x++)
        {
            for (int z = 0; z < Chunk.DEPTH; z++)
            {
                for (int y = 0; y < 5; y++)
                {
                    if (y <= rng.Next(5))
                        blocks[Idx(x, y, z)] = BlockType.Bedrock;
                }

                for (int y = H - 5; y < H; y++)
                {
                    if (y >= H - 1 - rng.Next(5))
                        blocks[Idx(x, y, z)] = BlockType.Bedrock;
                }
            }
        }
    }

    private List<(int x, int y, int z)> PlaceFeatures(BlockType[] blocks, int chunkX, int chunkZ)
    {
        var rng = new NetherRng(NetherRng.ChunkSeed(mSeed, chunkX, chunkZ, 0xFEA7));
        var lavaFalls = new List<(int x, int y, int z)>();

        BlockType Get(int x, int y, int z) => blocks[Idx(x, y, z)];
        void Set(int x, int y, int z, BlockType t) => blocks[Idx(x, y, z)] = t;
        bool InChunk(int x, int y, int z) => x >= 0 && x < Chunk.WIDTH && z >= 0 && z < Chunk.DEPTH && y >= 1 && y < H - 1;

        // Lava falls: a source tucked into a wall with exactly one open face (and rock above it)
        for (int i = 0; i < 8; i++)
        {
            int x = 1 + rng.Next(14);
            int y = 4 + rng.Next(H - 10);
            int z = 1 + rng.Next(14);
            if (Get(x, y, z) != BlockType.Emberstone || Get(x, y + 1, z) != BlockType.Emberstone)
                continue;

            int rock = 0, open = 0;
            foreach (var n in new[] { Get(x - 1, y, z), Get(x + 1, y, z), Get(x, y, z - 1), Get(x, y, z + 1), Get(x, y - 1, z) })
            {
                if (n == BlockType.Emberstone) rock++;
                else if (n == BlockType.Air) open++;
            }

            if (rock == 4 && open == 1)
            {
                Set(x, y, z, BlockType.Lava);
                lavaFalls.Add((x, y, z));
            }
        }

        int fireClusters = 1 + rng.Next(1 + rng.Next(10));
        for (int c = 0; c < fireClusters; c++)
        {
            int ox = rng.Next(16);
            int startY = LAVA_LEVEL + 1 + rng.Next(H - LAVA_LEVEL - 12);
            int oz = rng.Next(16);
            int oy = FloorBelow(blocks, ox, startY, oz);
            if (oy < 0)
                continue;

            for (int i = 0; i < 64; i++)
            {
                int x = ox + rng.Next(8) - rng.Next(8);
                int y = oy + rng.Next(4) - rng.Next(4);
                int z = oz + rng.Next(8) - rng.Next(8);
                if (InChunk(x, y, z) && Get(x, y, z) == BlockType.Air && Get(x, y - 1, z) == BlockType.Emberstone)
                {
                    Set(x, y, z, BlockType.Fire);
                }
            }
        }

        // Glowstone: clumps hanging from netherrack ceilings, each cell joining only if it touches exactly one glowstone
        int attempts = rng.Next(rng.Next(10) + 1) + 10;
        for (int bl = 0; bl < attempts; bl++)
        {
            int ox = 2 + rng.Next(12);
            int oz = 2 + rng.Next(12);
            int oy = 4 + rng.Next(H - 8);
            if (Get(ox, oy, oz) != BlockType.Air || Get(ox, oy + 1, oz) != BlockType.Emberstone)
                continue;

            Set(ox, oy, oz, BlockType.Glowstone);
            for (int i = 0; i < 900; i++)
            {
                int x = ox + rng.Next(6) - rng.Next(6);
                int y = oy - rng.Next(10);
                int z = oz + rng.Next(6) - rng.Next(6);
                if (!InChunk(x, y, z) || Get(x, y, z) != BlockType.Air)
                    continue;

                int touching = 0;
                if (x > 0 && Get(x - 1, y, z) == BlockType.Glowstone) touching++;
                if (x < Chunk.WIDTH - 1 && Get(x + 1, y, z) == BlockType.Glowstone) touching++;
                if (Get(x, y - 1, z) == BlockType.Glowstone) touching++;
                if (Get(x, y + 1, z) == BlockType.Glowstone) touching++;
                if (z > 0 && Get(x, y, z - 1) == BlockType.Glowstone) touching++;
                if (z < Chunk.DEPTH - 1 && Get(x, y, z + 1) == BlockType.Glowstone) touching++;

                if (touching == 1)
                {
                    Set(x, y, z, BlockType.Glowstone);
                }
            }
        }

        foreach (var kind in new[] { BlockType.BrownMushroom, BlockType.RedMushroom })
        {
            if (rng.Next(2) != 0)
                continue;

            int ox = rng.Next(16);
            int startY = LAVA_LEVEL + 1 + rng.Next(H - LAVA_LEVEL - 12);
            int oz = rng.Next(16);
            int oy = FloorBelow(blocks, ox, startY, oz);
            if (oy < 0)
                continue;

            for (int i = 0; i < 64; i++)
            {
                int x = ox + rng.Next(8) - rng.Next(8);
                int y = oy + rng.Next(4) - rng.Next(4);
                int z = oz + rng.Next(8) - rng.Next(8);
                if (!InChunk(x, y, z) || Get(x, y, z) != BlockType.Air)
                    continue;

                var below = Get(x, y - 1, z);
                if (below is BlockType.Emberstone or BlockType.MireSand or BlockType.Gravel)
                {
                    Set(x, y, z, kind);
                }
            }
        }

        return lavaFalls;
    }

    private static int FloorBelow(BlockType[] blocks, int x, int y, int z)
    {
        if (blocks[Idx(x, y, z)] != BlockType.Air)
            return -1;

        while (y - 1 > LAVA_LEVEL && blocks[Idx(x, y - 1, z)] == BlockType.Air)
        {
            y--;
        }

        return blocks[Idx(x, y - 1, z)] == BlockType.Emberstone ? y : -1;
    }

    public void BuildBiomeCaches(Chunk chunk, int coordX, int coordZ)
    {
        // One neutral biome entry for every column, so cached arrays are consistent
        for (int i = 0; i < chunk.Biomes.Length; i++)
        {
            chunk.Biomes[i] = 0;
            chunk.GrassTint[i] = Vector3.One;
            chunk.FoliageTint[i] = Vector3.One;
            chunk.TuftTint[i] = Vector3.One;
        }
    }
}

/// <summary>SplitMix64 for world generation: the same sequence on every run and machine.</summary>
internal struct NetherRng
{
    private ulong mState;

    public NetherRng(ulong seed)
    {
        mState = seed;
    }

    private static ulong Mix(ulong z)
    {
        unchecked
        {
            z += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    public static ulong ChunkSeed(int worldSeed, int chunkX, int chunkZ, ulong salt)
    {
        unchecked
        {
            ulong h = Mix((ulong)(long)worldSeed ^ ((ulong)(long)chunkX * 0xC2B2AE3D27D4EB4FUL));
            h = Mix(h ^ ((ulong)(long)chunkZ * 0x165667B19E3779F9UL));
            return Mix(h ^ salt);
        }
    }

    public ulong NextU64()
    {
        unchecked
        {
            mState += 0x9E3779B97F4A7C15UL;
            ulong z = mState;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    public int Next(int bound) => (int)((NextU64() >> 33) % (ulong)bound);
}
