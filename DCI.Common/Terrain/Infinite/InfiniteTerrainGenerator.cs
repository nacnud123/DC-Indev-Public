using DCI.Terrain.Blocks;

namespace DCI.Terrain.Infinite;

public sealed class InfiniteTerrainGenerator : IChunkGenerator
{
    private const int SEA_LEVEL = 64, BEDROCK_HEIGHT = 3;

    private readonly int mSeed;
    private readonly BiomeSampler mBiomes;

    private readonly StructureScatterer mStructures;


    private readonly FastNoiseLite mContinent, mRuggedness, mHills, mDetail, mFold, mIslands;

    private readonly FastNoiseLite mSurfaceDepthNoise, mSandNoise, mGravelNoise;

    private const int H_STEP = 4, V_STEP = 8;
    private const int GRID_X = Chunk.WIDTH / H_STEP + 1;
    private const int GRID_Y = Chunk.HEIGHT / V_STEP + 1;
    private const int GRID_Z = Chunk.DEPTH / H_STEP + 1;

    private const int CANE_ATTEMPTS = 1;

    public InfiniteTerrainGenerator(int seed)
    {
        mSeed = seed;

        mContinent = MakeNoise(seed + 1, octaves: 4, frequency: 1f / 900f, FastNoiseLite.NoiseType.OpenSimplex2);
        mRuggedness = MakeNoise(seed + 2, octaves: 3, frequency: 1f / 500f, FastNoiseLite.NoiseType.OpenSimplex2);
        mHills = MakeNoise(seed + 3, octaves: 5, frequency: 1f / 140f, FastNoiseLite.NoiseType.OpenSimplex2);
        mDetail = MakeNoise(seed + 4, octaves: 3, frequency: 1f / 56f, FastNoiseLite.NoiseType.OpenSimplex2);
        mFold = MakeNoise(seed + 5, octaves: 4, frequency: 1f / 90f, FastNoiseLite.NoiseType.OpenSimplex2);
        mIslands = MakeNoise(seed + 6, octaves: 2, frequency: 1f / 40f, FastNoiseLite.NoiseType.OpenSimplex2);

        mSurfaceDepthNoise = MakeNoise(seed + 20, octaves: 4, frequency: 0.06f);
        mSandNoise = MakeNoise(seed + 21, octaves: 4, frequency: 0.03f);
        mGravelNoise = MakeNoise(seed + 22, octaves: 4, frequency: 0.03f);

        mBiomes = new BiomeSampler(seed);
        mStructures = new StructureScatterer(seed, GetHeight, mBiomes.GetBiome);
    }

    /// <summary>Ruggedness noise below RUGGED_START is calm land and above RUGGED_FULL fully hilly; raise both for more flat ground</summary>
    private const double RUGGED_START = -0.1, RUGGED_FULL = 0.45;
    private const double CALM_RELIEF = 1.5, CALM_FOLD = 0.35, CALM_DETAIL = 0.15;
    private const double FULL_DETAIL = 0.6;

    private (double Surface, double Squash, double Fold, double Detail) Shape(int wx, int wz)
    {
        var (_, humid) = mBiomes.GetClimate(wx, wz);

        double land = SmoothStep(-0.45, 0.2, mContinent.GetNoise(wx, wz)); // 0 open sea, 1 inland
        // Most of the world sits at either end: calm plains, or the hills as before
        double rugged = SmoothStep(RUGGED_START, RUGGED_FULL, mRuggedness.GetNoise(wx, wz));

        double wet = 1.0 - 0.55 * humid * humid;
        double relief = (CALM_RELIEF + rugged * 1.5 + rugged * rugged * 22.0) * land * wet;
        double surface = SEA_LEVEL - 9 + land * 17.0 + mHills.GetNoise(wx, wz) * relief + rugged * land * 8.0;
        double fold = (CALM_FOLD + rugged * 0.85 + rugged * 4.5 * land) * wet;
        double detail = CALM_DETAIL + (FULL_DETAIL - CALM_DETAIL) * rugged;
        return (surface, 4.0 + rugged * 8.0, fold, detail);
    }

    private static double SmoothStep(double edge0, double edge1, double x)
    {
        double t = Math.Clamp((x - edge0) / (edge1 - edge0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }

    private float DensityAt(int wx, int y, int wz, (double Surface, double Squash, double Fold, double Detail) shape)
    {
        var (surface, squash, fold, detail) = shape;

        // The fold field bends the ground over itself, so hilly land gets overhangs, arches and spires
        double density = (surface - y) / squash
            + mFold.GetNoise(wx, y * 1.1f, wz) * fold
            + mDetail.GetNoise(wx, y * 1.5f, wz) * detail;

        double island = mIslands.GetNoise(wx, y * 2f, wz) - 0.5;
        if (island > 0)
            density += island * 9.0 * fold / 4.0;

        if (y > Chunk.HEIGHT - 28)
            density -= (y - (Chunk.HEIGHT - 28)) * 0.2;

        return (float)density;
    }

    private float[,,] BuildDensityGrid(int chunkX, int chunkZ)
    {
        var grid = new float[GRID_X, GRID_Y, GRID_Z];
        for (int gx = 0; gx < GRID_X; gx++)
        {
            for (int gz = 0; gz < GRID_Z; gz++)
            {
                int wx = chunkX * Chunk.WIDTH + gx * H_STEP, wz = chunkZ * Chunk.DEPTH + gz * H_STEP;
                var shape = Shape(wx, wz);
                for (int gy = 0; gy < GRID_Y; gy++)
                {
                    grid[gx, gy, gz] = DensityAt(wx, gy * V_STEP, wz, shape);
                }
            }
        }

        return grid;
    }

    private static float TrilinearSample(float[,,] grid, int x, int y, int z)
    {
        int gx = x / H_STEP, gy = y / V_STEP, gz = z / H_STEP;
        float fx = (x % H_STEP) / (float)H_STEP, fy = (y % V_STEP) / (float)V_STEP, fz = (z % H_STEP) / (float)H_STEP;

        float Lerp(float a, float b, float f) => a + (b - a) * f;
        float x00 = Lerp(grid[gx, gy, gz], grid[gx + 1, gy, gz], fx);
        float x10 = Lerp(grid[gx, gy + 1, gz], grid[gx + 1, gy + 1, gz], fx);
        float x01 = Lerp(grid[gx, gy, gz + 1], grid[gx + 1, gy, gz + 1], fx);
        float x11 = Lerp(grid[gx, gy + 1, gz + 1], grid[gx + 1, gy + 1, gz + 1], fx);

        return Lerp(Lerp(x00, x10, fy), Lerp(x01, x11, fy), fz);
    }

    private static FastNoiseLite MakeNoise(int seed, int octaves, float frequency,
        FastNoiseLite.NoiseType type = FastNoiseLite.NoiseType.Perlin)
    {
        var fn = new FastNoiseLite(seed);
        fn.SetNoiseType(type);
        fn.SetFractalType(FastNoiseLite.FractalType.FBm);
        fn.SetFractalOctaves(octaves);
        fn.SetFrequency(frequency);
        return fn;
    }

    /// <summary>NOT HashCode.Combine. randomized per process. This mix is stable forever, on every machine.</summary>
    private static int ChunkSeed(int seed, int chunkX, int chunkZ)
    {
        unchecked
        {
            int h = seed;
            h = h * 31 + chunkX * (int)0x9E3779B1;
            h = h * 31 + chunkZ * (int)0x85EBCA6B;
            h ^= h >> 15;
            h *= (int)0xC2B2AE35;
            h ^= h >> 13;
            return h;
        }
    }


    private int GetHeight(int wx, int wz)
    {
        int x0 = wx & ~(H_STEP - 1), z0 = wz & ~(H_STEP - 1);
        float fx = (wx - x0) / (float)H_STEP, fz = (wz - z0) / (float)H_STEP;
        var s00 = Shape(x0, z0);
        var s10 = Shape(x0 + H_STEP, z0);
        var s01 = Shape(x0, z0 + H_STEP);
        var s11 = Shape(x0 + H_STEP, z0 + H_STEP);

        float Column(int gy)
        {
            int y = gy * V_STEP;
            float d00 = DensityAt(x0, y, z0, s00), d10 = DensityAt(x0 + H_STEP, y, z0, s10);
            float d01 = DensityAt(x0, y, z0 + H_STEP, s01), d11 = DensityAt(x0 + H_STEP, y, z0 + H_STEP, s11);
            float a = d00 + (d10 - d00) * fx, b = d01 + (d11 - d01) * fx;
            return a + (b - a) * fz;
        }

        float upper = Column(GRID_Y - 1);
        for (int gy = GRID_Y - 2; gy >= 0; gy--)
        {
            float lower = Column(gy);
            for (int y = V_STEP - 1; y >= 0; y--)
            {
                if (lower + (upper - lower) * (y / (float)V_STEP) > 0)
                    return gy * V_STEP + y;
            }
            upper = lower;
        }
        return 0;
    }

    public void Generate(Chunk chunk, int chunkX, int chunkZ)
    {
        int originX = chunkX * Chunk.WIDTH, originZ = chunkZ * Chunk.DEPTH;
        var rng = new Random(ChunkSeed(mSeed, chunkX, chunkZ)); // seeded per chunk and unshared, so no locking

        BuildBiomeCaches(chunk, chunkX, chunkZ);

        var density = BuildDensityGrid(chunkX, chunkZ);
        var temps = new double[Chunk.WIDTH * Chunk.DEPTH];

        for (int lx = 0; lx < Chunk.WIDTH; lx++)
        {
            for (int lz = 0; lz < Chunk.DEPTH; lz++)
            {
                int wx = originX + lx, wz = originZ + lz;
                var (biomeType, temp, _) = mBiomes.Sample(wx, wz);
                var biome = BiomeRegistry.Get(biomeType);

                temps[lx + lz * Chunk.WIDTH] = temp;

                // Scan down for the real surface, since density can leave air pockets
                int topSolidY = Chunk.HEIGHT - 1;

                while (topSolidY > 0 && TrilinearSample(density, lx, topSolidY, lz) <= 0f)
                {
                    topSolidY--;
                }

                int dirtDepth = Math.Clamp(3 + (int)(mSurfaceDepthNoise.GetNoise(wx, wz) * 3f), 2, 8);

                bool nearSeaLevel = topSolidY is >= SEA_LEVEL - 4 and <= SEA_LEVEL + 4;
                bool sandPatch = nearSeaLevel && mSandNoise.GetNoise(wx, wz) + (float)rng.NextDouble() * 0.2f > 0f;
                bool gravelPatch =
                    nearSeaLevel && mGravelNoise.GetNoise(wx, wz) + (float)rng.NextDouble() * 0.2f > 0.6f;

                for (int y = 0; y < Chunk.HEIGHT; y++)
                {
                    BlockType block;
                    if (y == 0)
                        block = BlockType.Bedrock;
                    else if (y < BEDROCK_HEIGHT && rng.NextDouble() < (BEDROCK_HEIGHT - y) / (double)BEDROCK_HEIGHT)
                        block = BlockType.Bedrock;
                    else
                    {
                        float d = TrilinearSample(density, lx, y, lz);
                        if (d <= 0f)
                            block = y <= SEA_LEVEL ? BlockType.Water : BlockType.Air;
                        else if (y >= topSolidY)
                            block = gravelPatch ? BlockType.Gravel
                                : topSolidY <= SEA_LEVEL + 1 || sandPatch ? BlockType.Sand
                                : biome.SurfaceBlock;
                        else if (y > topSolidY - dirtDepth)
                            block = biome.FillerBlock;
                        else
                            block = BlockType.Stone;
                    }

                    // Outside the branch, so the bedrock picked above is written too
                    if (block != BlockType.Air)
                    {
                        chunk.SetBlockGenerating(lx, y, lz, block);
                    }
                }
            }
        }

        // Ores scattered after caves so veins aren't carved into space the carver is about to hollow out
        CaveCarver.CarveInto(chunk, mSeed);

        for (int i = 0; i < 50; i++)
        {
            TrySpring(chunk, rng, BlockType.Water, rng.Next(rng.Next(120) + 8));
        }

        for (int i = 0; i < 20; i++)
        {
            TrySpring(chunk, rng, BlockType.Lava, rng.Next(rng.Next(rng.Next(112) + 8) + 8));
        }

        ScatterOres(chunk, chunkX, chunkZ, rng);
        ScatterTrees(chunk, chunkX, chunkZ, rng);
        ScatterHugeMushrooms(chunk, chunkX, chunkZ);
        ScatterVegetation(chunk, chunkX, chunkZ, rng);
        ScatterSugarCane(chunk, rng);
        ScatterPumpkins(chunk, rng);

        // Structures placed last so a later cave/tree pass can't eat into a prefab
        mStructures.ScatterInto(chunk, chunkX, chunkZ);

        // After everything else, so no cave or lake carved later can leave snow hanging in the air
        Frost(chunk, temps);
    }

    private static void Frost(Chunk chunk, double[] temps)
    {
        for (int lx = 0; lx < Chunk.WIDTH; lx++)
        {
            for (int lz = 0; lz < Chunk.DEPTH; lz++)
            {
                int y = Chunk.HEIGHT - 2;
                while (y > 0 && chunk.GetBlock(lx, y, lz) == BlockType.Air)
                {
                    y--;
                }

                double temp = temps[lx + lz * Chunk.WIDTH] - Math.Max(0, y - SEA_LEVEL) / 64.0 * 0.3;
                if (temp >= 0.15)
                    continue;

                var top = chunk.GetBlock(lx, y, lz);
                if (top == BlockType.Water && chunk.GetMetadata(lx, y, lz) == 0)
                {
                    chunk.SetBlockGenerating(lx, y, lz, BlockType.Ice);
                }
                else if (BlockRegistry.IsSolid(top))
                {
                    chunk.SetBlockGenerating(lx, y + 1, lz, BlockType.SnowLayer);
                }
                else if (BlockRegistry.Get(top).IsReplaceable && BlockRegistry.IsSolid(chunk.GetBlock(lx, y - 1, lz)))
                {
                    chunk.SetBlockGenerating(lx, y, lz, BlockType.SnowLayer);
                }
            }
        }
    }



    /// <summary>Tall grass, flowers and lakes</summary>
    private void ScatterVegetation(Chunk chunk, int chunkX, int chunkZ, Random rng)
    {
        var biome = BiomeRegistry.Get(mBiomes.GetBiome(chunkX * Chunk.WIDTH, chunkZ * Chunk.DEPTH));

        for (int i = 0; i < biome.TallGrassPerChunk; i++)
        {
            int lx = rng.Next(Chunk.WIDTH), lz = rng.Next(Chunk.DEPTH);
            int y = TopGrassY(chunk, lx, lz);
            if (y < 0)
                continue;

            if (rng.Next(8) == 0)
            {
                chunk.SetBlockGenerating(lx, y + 1, lz,
                    rng.Next(2) == 0 ? BlockType.YellowFlower : BlockType.RedFlower);
            }
            else
            {
                chunk.SetBlockGenerating(lx, y + 1, lz, BlockType.GrassTuft);
                if (biome.TreeShape == TreeShape.Spruce && rng.Next(3) != 0)
                {
                    chunk.SetMetadataGenerating(lx, y + 1, lz, BlockGrassTuft.FERN);
                }
            }
        }

        if (biome.SurfaceBlock == BlockType.Sand && biome.IsDry)
        {
            Cluster(chunk, rng, tries: 10,
                (lx, y, lz) => PlaceCactus(chunk, lx, y, lz, 1 + rng.Next(rng.Next(3) + 1)));

            for (int i = 0; i < 2; i++)
            {
                Cluster(chunk, rng, tries: 4,
                    (lx, y, lz) => PlaceOn(chunk, lx, y, lz, BlockType.DeadBush, BlockType.Sand));
            }
        }

        if (rng.Next(5) == 0)
        {
            CarveLake(chunk, rng);
        }

        if (rng.Next(7) == 0)
        {
            CarveLake(chunk, rng, BlockType.Lava, rng.Next(12) == 0 ? null : rng.Next(8, 56));
        }

        int cx = rng.Next(Chunk.WIDTH), cz = rng.Next(Chunk.DEPTH), top = SurfaceY(chunk, cx, cz);
        if (top > 0 && chunk.GetBlock(cx, top, cz) == BlockType.Water)
        {
            ScatterOreVein(chunk, chunkX, chunkZ, rng, BlockType.Clay, veinsPerChunk: 1, sizeScale: 20, maxY: top,
                replace: BlockType.Sand);
        }

        if (rng.Next(4) == 0)
        {
            ScatterMushrooms(chunk, rng, BlockType.BrownMushroom);
        }
        if (rng.Next(8) == 0)
        {
            ScatterMushrooms(chunk, rng, BlockType.RedMushroom);
        }
    }

    private static int TopGrassY(Chunk chunk, int lx, int lz)
    {
        for (int y = Chunk.HEIGHT - 2; y >= 0; y--)
        {
            if (chunk.GetBlock(lx, y, lz) == BlockType.Grass && chunk.GetBlock(lx, y + 1, lz) == BlockType.Air)
                return y;
        }

        return -1;
    }

    /// <summary>A pool: an irregular bowl dug where the rim is solid all round, filled to the brim; open air is cleared above it</summary>
    private static void CarveLake(Chunk chunk, Random rng, BlockType fluid = BlockType.Water, int? startY = null)
    {
        const int C = 8; // centred, so the bowl stays inside this chunk

        int level = startY ?? Chunk.HEIGHT - 2;
        while (level > 1 && !BlockRegistry.IsSolid(chunk.GetBlock(C, level, C)))
        {
            level--;
        }

        if (level < 4 || level > Chunk.HEIGHT - 6)
            return;

        double rx = 2.5 + rng.NextDouble() * 3.0, rz = 2.5 + rng.NextDouble() * 3.0;
        int depth = 2 + rng.Next(3);
        double phase1 = rng.NextDouble() * MathF.Tau, phase2 = rng.NextDouble() * MathF.Tau;

        double Reach(int lx, int lz)
        {
            double dx = (lx - C + 0.5) / rx, dz = (lz - C + 0.5) / rz;
            double angle = Math.Atan2(dz, dx);
            double shore = 1.0 + 0.18 * Math.Sin(3 * angle + phase1) + 0.12 * Math.Sin(5 * angle + phase2);
            return Math.Sqrt(dx * dx + dz * dz) / shore;
        }

        // The bowl must not touch the chunk edge, and the ground round it must hold the fluid in
        for (int lx = 0; lx < Chunk.WIDTH; lx++)
        {
            for (int lz = 0; lz < Chunk.DEPTH; lz++)
            {
                bool inside = Reach(lx, lz) < 1.0;
                if (inside && (lx == 0 || lz == 0 || lx == Chunk.WIDTH - 1 || lz == Chunk.DEPTH - 1))
                    return;
                if (inside || Reach(lx, lz) > 1.4)
                    continue;

                var rim = chunk.GetBlock(lx, level, lz);
                var aboveRim = chunk.GetBlock(lx, level + 1, lz);
                if (!BlockRegistry.IsSolid(rim) || aboveRim is BlockType.Water or BlockType.Lava)
                    return;
            }
        }

        for (int lx = 1; lx < Chunk.WIDTH - 1; lx++)
        {
            for (int lz = 1; lz < Chunk.DEPTH - 1; lz++)
            {
                double t = Reach(lx, lz);
                if (t >= 1.0)
                    continue;

                int columnDepth = Math.Max(1, (int)Math.Round(depth * (1.0 - t * t)));
                for (int y = level - columnDepth + 1; y <= level; y++)
                {
                    chunk.SetBlockGenerating(lx, y, lz, fluid);
                }
                for (int y = level + 1; y <= level + 3; y++)
                {
                    chunk.SetBlockGenerating(lx, y, lz, BlockType.Air);
                }

                if (fluid != BlockType.Lava)
                    continue;

                int bottom = level - columnDepth;
                if (!BlockRegistry.IsSolid(chunk.GetBlock(lx, bottom, lz)))
                {
                    chunk.SetBlockGenerating(lx, bottom, lz, BlockType.Stone);
                }
                foreach (var (ox, oz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    if (Reach(lx + ox, lz + oz) < 1.0)
                        continue;
                    for (int y = level - columnDepth + 1; y <= level; y++)
                    {
                        if (!BlockRegistry.IsSolid(chunk.GetBlock(lx + ox, y, lz + oz)))
                        {
                            chunk.SetBlockGenerating(lx + ox, y, lz + oz, BlockType.Stone);
                        }
                    }
                }
            }
        }
    }

    private void ScatterOres(Chunk chunk, int chunkX, int chunkZ, Random rng)
    {
        ScatterOreVein(chunk, chunkX, chunkZ, rng, BlockType.Dirt, veinsPerChunk: 20, sizeScale: 20,
            maxY: Chunk.HEIGHT);
        ScatterOreVein(chunk, chunkX, chunkZ, rng, BlockType.Gravel, veinsPerChunk: 10, sizeScale: 20,
            maxY: Chunk.HEIGHT);

        ScatterOreVein(chunk, chunkX, chunkZ, rng, BlockType.CoalOre, veinsPerChunk: 16, sizeScale: 6,
            maxY: (Chunk.HEIGHT * 4) / 5);
        ScatterOreVein(chunk, chunkX, chunkZ, rng, BlockType.IronOre, veinsPerChunk: 10, sizeScale: 4,
            maxY: (Chunk.HEIGHT * 3) / 5);
        ScatterOreVein(chunk, chunkX, chunkZ, rng, BlockType.GoldOre, veinsPerChunk: 2, sizeScale: 3,
            maxY: (Chunk.HEIGHT * 2) / 5);
        ScatterOreVein(chunk, chunkX, chunkZ, rng, BlockType.VoltiteOre, veinsPerChunk: 6, sizeScale: 4,
            maxY: Chunk.HEIGHT / 8);
        ScatterOreVein(chunk, chunkX, chunkZ, rng, BlockType.MithrilOre, veinsPerChunk: 1, sizeScale: 3,
            maxY: Chunk.HEIGHT / 4);
        ScatterOreVein(chunk, chunkX, chunkZ, rng, BlockType.DiamondOre, veinsPerChunk: 1, sizeScale: 2,
            maxY: Chunk.HEIGHT / 5);
    }

    private void ScatterOreVein(Chunk chunk, int chunkX, int chunkZ, Random rng, BlockType ore,
        int veinsPerChunk, int sizeScale, int maxY, BlockType replace = BlockType.Stone)
    {
        int originX = chunkX * Chunk.WIDTH, originZ = chunkZ * Chunk.DEPTH;

        for (int i = 0; i < veinsPerChunk; i++)
        {
            float x = rng.Next(Chunk.WIDTH), y = rng.Next(Math.Max(1, maxY)), z = rng.Next(Chunk.DEPTH);
            int length = Math.Max(1,
                (int)(((float)rng.NextDouble() + (float)rng.NextDouble()) * 75f * sizeScale / 100f));
            float yaw = (float)rng.NextDouble() * MathF.PI * 2f, yawVel = 0f;
            float pitch = (float)rng.NextDouble() * MathF.PI * 2f, pitchVel = 0f;

            for (int step = 0; step < length; step++)
            {
                x += MathF.Sin(yaw) * MathF.Cos(pitch);
                z += MathF.Cos(yaw) * MathF.Cos(pitch);
                y += MathF.Sin(pitch);

                yaw += yawVel * 0.2f;
                yawVel = yawVel * 0.9f + (float)rng.NextDouble() - (float)rng.NextDouble();
                pitch = (pitch + pitchVel * 0.5f) * 0.5f;
                pitchVel = pitchVel * 0.9f + (float)rng.NextDouble() - (float)rng.NextDouble();

                float radius = MathF.Sin(step * MathF.PI / length) * sizeScale / 100f + 1f;

                for (int bx = (int)(x - radius); bx <= (int)(x + radius); bx++)
                {
                    for (int by = (int)(y - radius); by <= (int)(y + radius); by++)
                    {
                        for (int bz = (int)(z - radius); bz <= (int)(z + radius); bz++)
                        {
                            float dx = bx - x, dy = by - y, dz = bz - z;
                            if (dx * dx + dy * dy * 2f + dz * dz >= radius * radius)
                                continue;

                            if (bx < 0 || bx >= Chunk.WIDTH || by < 0 || by >= Chunk.HEIGHT || bz < 0 ||
                                bz >= Chunk.DEPTH)
                                continue;


                            if (chunk.GetBlock(bx, by, bz) == replace)
                            {
                                chunk.SetBlockGenerating(bx, by, bz, ore);
                            }
                        }
                    }
                }
            }
        }
    }

    /// <summary>Trees stay inside this chunk, since neighbours may not exist yet; a canopy that would cross the border is skipped</summary>
    private void ScatterTrees(Chunk chunk, int chunkX, int chunkZ, Random rng)
    {
        var biome = BiomeRegistry.Get(mBiomes.GetBiome(chunkX * Chunk.WIDTH, chunkZ * Chunk.DEPTH));
        var canvas = new ChunkCanvas(chunk);

        for (int i = 0; i < biome.TreesPerChunk; i++)
        {
            var shape = biome.PickTree(rng);
            int margin = TreeShapes.MaxRadius(shape) + 1;
            int lx = rng.Next(margin, Chunk.WIDTH - margin);
            int lz = rng.Next(margin, Chunk.DEPTH - margin);

            int groundY = FindGroundY(chunk, lx, lz);
            if (groundY < 0 || groundY + 14 >= Chunk.HEIGHT)
                continue;

            TreeShapes.Grow(canvas, shape, lx, groundY + 1, lz, rng);
        }
    }

    private sealed class ChunkCanvas(Chunk chunk) : ITreeCanvas
    {
        public BlockType Get(int x, int y, int z) => chunk.GetBlock(x, y, z);

        public void Set(int x, int y, int z, BlockType block, byte metadata)
        {
            if (x < 0 || x >= Chunk.WIDTH || z < 0 || z >= Chunk.DEPTH || y < 0 || y >= Chunk.HEIGHT)
                return;

            chunk.SetBlockGenerating(x, y, z, block);
            chunk.SetMetadataGenerating(x, y, z, metadata);
        }
    }

    private static int FindGroundY(Chunk chunk, int lx, int lz)
    {
        for (int y = Chunk.HEIGHT - 1; y >= 0; y--)
        {
            if (chunk.GetBlock(lx, y, lz) == BlockType.Grass)
                return y;
        }

        return -1;
    }

    /// <summary>Biome and tint caches, also rebuilt for chunks loaded from disk since they aren't saved</summary>
    public void BuildBiomeCaches(Chunk chunk, int chunkX, int chunkZ)
    {
        int originX = chunkX * Chunk.WIDTH, originZ = chunkZ * Chunk.DEPTH;

        for (int lx = 0; lx < Chunk.WIDTH; lx++)
        {
            for (int lz = 0; lz < Chunk.DEPTH; lz++)
            {
                int wx = originX + lx, wz = originZ + lz;
                int i = lx + lz * Chunk.WIDTH;

                chunk.Biomes[i] = (byte)mBiomes.GetBiome(wx, wz);
                chunk.GrassTint[i] = SmoothTint(wx, wz, foliage: false);
                chunk.FoliageTint[i] = SmoothTint(wx, wz, foliage: true);
                var (tx, tz) = TuftTintSamplePos(wx, wz);
                chunk.TuftTint[i] = SmoothTint(tx, tz, foliage: false);
            }
        }
    }

    private static (int X, int Z) TuftTintSamplePos(int wx, int wz)
    {
        long h = wx * 3129871 + wz * 6129781;
        h = h * h * 42317861L + h * 11L;
        return (wx + (int)(h >> 14 & 31L), wz + (int)(h >> 24 & 31L));
    }

    private Vector3 SmoothTint(int wx, int wz, bool foliage)
    {
        Vector3 sum = Vector3.Zero;
        for (int dx = -2; dx <= 2; dx++)
        {
            for (int dz = -2; dz <= 2; dz++)
            {
                var def = BiomeRegistry.Get(mBiomes.GetBiome(wx + dx * 4, wz + dz * 4));
                sum += foliage ? def.FoliageTint : def.GrassTint;
            }
        }

        return sum / 25f;
    }

    private void ScatterPumpkins(Chunk chunk, Random rng)
    {
        if (rng.Next(50) != 0)
            return;

        int cx = rng.Next(Chunk.WIDTH), cz = rng.Next(Chunk.DEPTH);

        for (int i = 0; i < 12; i++)
        {
            int x = Math.Clamp(cx + rng.Next(-3, 4), 0, Chunk.WIDTH - 1);
            int z = Math.Clamp(cz + rng.Next(-3, 4), 0, Chunk.DEPTH - 1);

            for (int y = Chunk.HEIGHT - 2; y > 0; y--)
            {
                if (chunk.GetBlock(x, y, z) != BlockType.Grass)
                    continue;

                if (chunk.GetBlock(x, y + 1, z) == BlockType.Air)
                {
                    chunk.SetBlockGenerating(x, y + 1, z, BlockType.Pumpkin);
                    chunk.SetMetadataGenerating(x, y + 1, z, (byte)rng.Next(4));
                }

                break;
            }
        }
    }

    private void ScatterSugarCane(Chunk chunk, Random rng)
    {
        for (int attempt = 0; attempt < CANE_ATTEMPTS; attempt++)
        {
            int cx = rng.Next(Chunk.WIDTH), cz = rng.Next(Chunk.DEPTH);

            for (int i = 0; i < 20; i++)
            {
                int lx = cx + rng.Next(4) - rng.Next(4), lz = cz + rng.Next(4) - rng.Next(4);

                if (lx < 1 || lx > Chunk.WIDTH - 2 || lz < 1 || lz > Chunk.DEPTH - 2)
                    continue;

                int ground = SurfaceY(chunk, lx, lz);
                if (ground < 0 ||
                    chunk.GetBlock(lx, ground, lz) is not (BlockType.Grass or BlockType.Dirt or BlockType.Sand) ||
                    !WaterBeside(chunk, lx, ground, lz))
                    continue;

                int height = 2 + rng.Next(rng.Next(3) + 1);
                for (int h = 1; h <= height && ground + h < Chunk.HEIGHT; h++)
                {
                    if (chunk.GetBlock(lx, ground + h, lz) != BlockType.Air)
                        break;
                    chunk.SetBlockGenerating(lx, ground + h, lz, BlockType.SugarCane);
                }
            }
        }
    }

    private static int SurfaceY(Chunk chunk, int lx, int lz)
    {
        for (int y = Chunk.HEIGHT - 2; y > 0; y--)
        {
            if (chunk.GetBlock(lx, y, lz) != BlockType.Air)
                return y;
        }

        return -1;
    }

    private static bool WaterBeside(Chunk chunk, int lx, int y, int lz) =>
        chunk.GetBlock(lx - 1, y, lz) == BlockType.Water || chunk.GetBlock(lx + 1, y, lz) == BlockType.Water ||
        chunk.GetBlock(lx, y, lz - 1) == BlockType.Water || chunk.GetBlock(lx, y, lz + 1) == BlockType.Water;

    private static void Cluster(Chunk chunk, Random rng, int tries, Action<int, int, int> place)
    {
        int cx = rng.Next(Chunk.WIDTH), cz = rng.Next(Chunk.DEPTH);
        for (int i = 0; i < tries; i++)
        {
            int lx = cx + rng.Next(8) - rng.Next(8), lz = cz + rng.Next(8) - rng.Next(8);

            if (lx < 1 || lx > Chunk.WIDTH - 2 || lz < 1 || lz > Chunk.DEPTH - 1)
                continue;

            int ground = SurfaceY(chunk, lx, lz);
            if (ground > 0)
            {
                place(lx, ground + 1, lz);
            }
        }
    }

    private static void PlaceCactus(Chunk chunk, int lx, int y, int lz, int height)
    {
        for (int h = 0; h < height; h++)
        {
            int py = y + h;
            if (chunk.GetBlock(lx, py, lz) != BlockType.Air ||
                chunk.GetBlock(lx, py - 1, lz) is not (BlockType.Sand or BlockType.Cactus))
                return;

            if (BlockRegistry.IsSolid(chunk.GetBlock(lx - 1, py, lz)) ||
                BlockRegistry.IsSolid(chunk.GetBlock(lx + 1, py, lz)) ||
                BlockRegistry.IsSolid(chunk.GetBlock(lx, py, lz - 1)) ||
                BlockRegistry.IsSolid(chunk.GetBlock(lx, py, lz + 1)))
                return;

            chunk.SetBlockGenerating(lx, py, lz, BlockType.Cactus);
        }
    }

    private static void PlaceOn(Chunk chunk, int lx, int y, int lz, BlockType plant, BlockType ground)
    {
        if (chunk.GetBlock(lx, y, lz) == BlockType.Air && chunk.GetBlock(lx, y - 1, lz) == ground)
        {
            chunk.SetBlockGenerating(lx, y, lz, plant);
        }
    }

    private static void ScatterMushrooms(Chunk chunk, Random rng, BlockType mushroom)
    {
        int cx = rng.Next(Chunk.WIDTH), cz = rng.Next(Chunk.DEPTH), cy = rng.Next(8, 60);
        for (int i = 0; i < 64; i++)
        {
            int lx = cx + rng.Next(8) - rng.Next(8),
                lz = cz + rng.Next(8) - rng.Next(8),
                y = cy + rng.Next(4) - rng.Next(4);
            if (lx < 0 || lx >= Chunk.WIDTH || lz < 0 || lz >= Chunk.DEPTH || y < 2)
                continue;
            if (chunk.GetBlock(lx, y, lz) == BlockType.Air && chunk.GetBlock(lx, y - 1, lz) == BlockType.Stone)
            {
                chunk.SetBlockGenerating(lx, y, lz, mushroom);
            }
        }
    }
    
    private static void TrySpring(Chunk chunk, Random rng, BlockType fluid, int y)
    {
        int lx = rng.Next(1, Chunk.WIDTH - 1), lz = rng.Next(1, Chunk.DEPTH - 1);
        if (y < 1 || y >= Chunk.HEIGHT - 1 || chunk.GetBlock(lx, y + 1, lz) != BlockType.Stone || chunk.GetBlock(lx, y - 1, lz) != BlockType.Stone)
            return;
        if (chunk.GetBlock(lx, y, lz) is not (BlockType.Air or BlockType.Stone))
            return;

        BlockType[] sides = [chunk.GetBlock(lx - 1, y, lz), chunk.GetBlock(lx + 1, y, lz), chunk.GetBlock(lx, y, lz - 1), chunk.GetBlock(lx, y, lz + 1)];
        if (sides.Count(b => b == BlockType.Stone) != 3 || sides.Count(b => b == BlockType.Air) != 1)
            return;

        chunk.SetBlockGenerating(lx, y, lz, fluid);
        (chunk.PendingBlockTicks ??= new()).Add(new Vector3i(chunk.ChunkX * Chunk.WIDTH + lx, y, chunk.ChunkZ * Chunk.DEPTH + lz));
    }

    private static double HugeMushroomChance(BiomeType biome) => biome switch
    {
        BiomeType.Swampland => 0.25,
        BiomeType.Rainforest => 0.05,
        _ => 0,
    };

    private void ScatterHugeMushrooms(Chunk chunk, int chunkX, int chunkZ)
    {
        // Its own random, so adding mushrooms doesn't shift every later roll (vegetation, cane, pumpkins)
        var rng = new Random(ChunkSeed(mSeed ^ 0x6D757368, chunkX, chunkZ));
        var biome = mBiomes.GetBiome(chunkX * Chunk.WIDTH + 8, chunkZ * Chunk.DEPTH + 8);
        if (rng.NextDouble() >= HugeMushroomChance(biome))
            return;

        int m = HugeMushrooms.RADIUS;
        int lx = rng.Next(m, Chunk.WIDTH - m), lz = rng.Next(m, Chunk.DEPTH - m);
        int ground = FindGroundY(chunk, lx, lz);
        if (ground > 0)
        {
            HugeMushrooms.Grow(new ChunkCanvas(chunk), lx, ground + 1, lz, red: rng.Next(2) == 0, rng);
        }
    }
}