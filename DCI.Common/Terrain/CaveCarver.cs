using DCI.Terrain.Blocks;

namespace DCI.Terrain;

/// <summary>Carves caves into one chunk: scans nearby columns for cave seeds and carves the worms, caverns and ravines that reach it</summary>
internal class CaveCarver
{

    /// <summary>Scan radius (in chunks) for cave seeds, wide enough for long worm tunnels starting elsewhere to still reach this chunk</summary>
    private const int CAVE_SEARCH_RADIUS = 8;
    private const int CAVE_MIN_Y = 2;
    private const int CAVE_MAX_Y = 126;
    private const float WORM_CAVE_CHANCE = 0.65f;
    private const float BRANCHING_CAVE_CHANCE = 0.30f;
    private const float CAVERN_CHANCE = 0.12f;
    private const float RAVINE_CHANCE = 0.02f;
    private const int MAX_BRANCH_DEPTH = 3;
    private const float CAVERN_START_CHANCE = 0.008f;

    private readonly int mChunkMinX, mChunkMinZ, mChunkMaxX, mChunkMaxZ;
    private Chunk? mTargetChunk;

    public CaveCarver(int chunkMinX, int chunkMinZ, int chunkMaxX, int chunkMaxZ)
    {
        mChunkMinX = chunkMinX;
        mChunkMinZ = chunkMinZ;
        mChunkMaxX = chunkMaxX;
        mChunkMaxZ = chunkMaxZ;
    }

    public void GenerateCaves(World world, int chunkX, int chunkZ, int seed)
    {
        var chunk = world.GetChunk(chunkX, chunkZ);
        if (chunk == null)
            return;

        CarveInto(chunk, seed);
    }

    /// <summary>Carves caves into a chunk not yet in the world; safe off the main thread since seeds come only from the world seed and column</summary>
    public static void CarveInto(Chunk chunk, int seed)
    {
        int minX = chunk.ChunkX * Chunk.WIDTH;
        int minZ = chunk.ChunkZ * Chunk.DEPTH;

        var carver = new CaveCarver(minX, minZ, minX + Chunk.WIDTH - 1, minZ + Chunk.DEPTH - 1)
        {
            mTargetChunk = chunk
        };

        carver.Run(chunk.ChunkX, chunk.ChunkZ, seed);
    }

    private void Run(int chunkX, int chunkZ, int seed)
    {
        for (int cx = chunkX - CAVE_SEARCH_RADIUS; cx <= chunkX + CAVE_SEARCH_RADIUS; cx++)
        {
            for (int cz = chunkZ - CAVE_SEARCH_RADIUS; cz <= chunkZ + CAVE_SEARCH_RADIUS; cz++)
            {
                var rng = new Random(HashSeed(seed, cx, cz));

                if (rng.Next(3) != 0)
                    continue;

                if (rng.NextDouble() < WORM_CAVE_CHANCE)
                {
                    SpawnWorms(cx, cz, rng, CarveWorm);
                }

                if (rng.NextDouble() < BRANCHING_CAVE_CHANCE)
                {
                    SpawnWorms(cx, cz, rng, (x, y, z, yaw, pitch, r, steps, rand) =>
                        CarveWormBranching(x, y, z, yaw, pitch, r, steps, rand, 0));
                }

                if (rng.NextDouble() < CAVERN_CHANCE)
                {
                    SpawnWorms(cx, cz, rng, CarveWormCavern);
                }

                if (rng.NextDouble() < RAVINE_CHANCE)
                {
                    CarveRavine(cx * Chunk.WIDTH + rng.Next(Chunk.WIDTH),
                        40 + rng.Next(40), cz * Chunk.DEPTH + rng.Next(Chunk.DEPTH), rng);
                }
            }
        }
    }

    private void SpawnWorms(int cx, int cz, Random rng, Action<float, float, float, float, float, float, int, Random> carver)
    {
        int count = 0;

        if (rng.NextDouble() < 0.80)
            count++;

        if (rng.NextDouble() < 0.50)
            count++;

        if (rng.NextDouble() < 0.25)
            count++;

        // Half of the time the first worm starts near the surface, so caves regularly open to the sky
        bool shallow = count > 0 && rng.NextDouble() < 0.5;

        for (int i = 0; i < count; i++)
        {
            float startX = cx * Chunk.WIDTH + rng.Next(Chunk.WIDTH);
            float startY = shallow && i == 0
                ? 50 + rng.Next(40)
                : rng.Next(rng.Next(CAVE_MAX_Y - 8) + 8);
            float startZ = cz * Chunk.DEPTH + rng.Next(Chunk.DEPTH);
            float yaw = RandAngle(rng);
            float pitch = RandFloat(rng) * MathF.PI * 0.25f;
            int length = 80 + rng.Next(80);
            float radius = 1.5f + RandFloat01(rng) * 4.5f;

            carver(startX, startY, startZ, yaw, pitch, radius, length, rng);
        }
    }

    private void CarveWorm(float x, float y, float z, float yaw, float pitch, float radius, int steps, Random rng)
    {
        for (int step = 0; step < steps; step++)
        {
            CarveSphere(x, y, z, radius);

            Advance(ref x, ref y, ref z, yaw, pitch);
            Wobble(rng, ref yaw, ref pitch, 0.7f, 0.3f, 0.5f);

            radius = Math.Clamp(radius + RandFloat(rng) * 0.3f, 1.0f, 6.0f);

            if (y < CAVE_MIN_Y || y > CAVE_MAX_Y)
                break;
        }
    }

    private void CarveWormBranching(float x, float y, float z, float yaw, float pitch, float radius, int steps, Random rng, int depth)
    {
        if (depth > MAX_BRANCH_DEPTH)
            return;

        for (int step = 0; step < steps; step++)
        {
            CarveSphere(x, y, z, radius);
            Advance(ref x, ref y, ref z, yaw, pitch);
            Wobble(rng, ref yaw, ref pitch, 0.7f, 0.3f, 0.5f);
            radius = Math.Clamp(radius + RandFloat(rng) * 0.3f, 0.8f, 6.0f);

            // 2% chance per step (after step 10) to spawn a diverging child branch at depth+1
            if (step > 10 && rng.NextDouble() < 0.02)
            {
                float branchYaw = yaw + RandFloat(rng) * MathF.PI * 0.8f;
                float branchPitch = pitch + RandFloat(rng) * 0.4f;
                float branchRad = radius * (0.6f + RandFloat01(rng) * 0.3f);

                CarveWormBranching(x, y, z, branchYaw, branchPitch, branchRad, steps / 2 + rng.Next(20), rng, depth + 1);
            }

            if (y < CAVE_MIN_Y || y > CAVE_MAX_Y)
                break;
        }
    }

    private void CarveWormCavern(float x, float y, float z, float yaw, float pitch, float radius, int steps, Random rng)
    {
        bool inCavern = false;
        int cavernTimer = 0, cavernMaxTimer = 0;

        for (int step = 0; step < steps; step++)
        {
            float effectiveRadius = radius;

            if (!inCavern && rng.NextDouble() < CAVERN_START_CHANCE)
            {
                inCavern = true;
                cavernTimer = 0;
                cavernMaxTimer = 8 + rng.Next(12);
            }

            if (inCavern)
            {
                // Sine envelope: 0 at start/end, 1 at midpoint, so the chamber swells and closes smoothly
                float t = (float)cavernTimer / cavernMaxTimer;
                effectiveRadius = radius + MathF.Sin(t * MathF.PI) * (3.0f + RandFloat01(rng) * 3.0f);
                if (++cavernTimer >= cavernMaxTimer)
                    inCavern = false;
            }

            CarveSphere(x, y, z, effectiveRadius);

            float speed = inCavern ? 0.5f : 1.0f;

            Advance(ref x, ref y, ref z, yaw, pitch, speed);
            Wobble(rng, ref yaw, ref pitch, 0.7f, 0.3f, 0.6f);

            if (y < CAVE_MIN_Y || y > CAVE_MAX_Y)
                break;
        }
    }

    private void CarveRavine(float startX, float startY, float startZ, Random rng)
    {
        float yaw = RandAngle(rng);
        int length = 40 + rng.Next(40);
        int height = 10 + rng.Next(20);
        int bottomY = (int)(startY - height / 2f);
        int topY = (int)(startY + height / 2f);
        float x = startX, z = startZ;

        for (int step = 0; step < length; step++)
        {
            float progress = (float)step / length;
            float width = 1.5f + MathF.Sin(progress * MathF.PI) * 3.0f;

            // Same rule as CarveSphere: a step whose slice of this chunk touches water isn't cut
            int sx0 = Math.Max((int)MathF.Floor(x - width), mChunkMinX), sx1 = Math.Min((int)MathF.Ceiling(x + width), mChunkMaxX);
            int sz0 = Math.Max((int)MathF.Floor(z - width), mChunkMinZ), sz1 = Math.Min((int)MathF.Ceiling(z + width), mChunkMaxZ);
            bool skip = sx0 <= sx1 && sz0 <= sz1 && TouchesWaterNear(sx0, sx1, bottomY, topY, sz0, sz1);

            for (int by = bottomY; by <= topY && !skip; by++)
            {
                for (int bx = (int)MathF.Floor(x - width); bx <= (int)MathF.Ceiling(x + width); bx++)
                {
                    for (int bz = (int)MathF.Floor(z - width); bz <= (int)MathF.Ceiling(z + width); bz++)
                    {
                        // Normalised distance keeps the cross section round
                        float dx = (bx - x) / width;
                        float dz = (bz - z) / width;
                        if (dx * dx + dz * dz <= 1.0f)
                        {
                            CarveBlock(bx, by, bz);
                        }
                    }
                }
            }

            x += MathF.Cos(yaw);
            z += MathF.Sin(yaw);
            yaw += RandFloat(rng) * 0.3f;
        }
    }

    private void CarveSphere(float cx, float cy, float cz, float radius)
    {
        int minX = (int)MathF.Floor(cx - radius), maxX = (int)MathF.Ceiling(cx + radius);
        int minZ = (int)MathF.Floor(cz - radius), maxZ = (int)MathF.Ceiling(cz + radius);

        if (maxX < mChunkMinX || minX > mChunkMaxX || maxZ < mChunkMinZ || minZ > mChunkMaxZ)
            return;

        float r2 = radius * radius;
        int minY = (int)MathF.Floor(cy - radius), maxY = (int)MathF.Ceiling(cy + radius);

        minX = Math.Max(minX, mChunkMinX);
        maxX = Math.Min(maxX, mChunkMaxX);
        minY = Math.Max(minY, CAVE_MIN_Y);
        maxY = Math.Min(maxY, CAVE_MAX_Y);
        minZ = Math.Max(minZ, mChunkMinZ);
        maxZ = Math.Min(maxZ, mChunkMaxZ);

        if (minY > maxY || TouchesWaterNear(minX, maxX, minY, maxY, minZ, maxZ))
            return;

        for (int bx = minX; bx <= maxX; bx++)
        {
            for (int by = minY; by <= maxY; by++)
            {
                for (int bz = minZ; bz <= maxZ; bz++)
                {
                    float dx = bx - cx, dy = by - cy, dz = bz - cz;

                    if (dx * dx + dy * dy + dz * dz <= r2)
                    {
                        CarveBlock(bx, by, bz);
                    }
                }
            }
        }
    }

    /// <summary>A segment whose box walls, or the layers above and below, hold water isn't carved, leaving stone against water</summary>
    private bool TouchesWaterNear(int minX, int maxX, int minY, int maxY, int minZ, int maxZ) =>
        TouchesWater(Math.Max(minX - 1, mChunkMinX), Math.Min(maxX + 1, mChunkMaxX), minY, maxY,
            Math.Max(minZ - 1, mChunkMinZ), Math.Min(maxZ + 1, mChunkMaxZ));

    private bool TouchesWater(int minX, int maxX, int minY, int maxY, int minZ, int maxZ)
    {
        for (int bx = minX; bx <= maxX; bx++)
        {
            for (int bz = minZ; bz <= maxZ; bz++)
            {
                bool wall = bx == minX || bx == maxX || bz == minZ || bz == maxZ;
                for (int by = maxY + 1; by >= minY - 1; by--)
                {
                    if (by >= 0 && by < Chunk.HEIGHT &&
                        mTargetChunk!.GetBlock(bx - mChunkMinX, by, bz - mChunkMinZ) == BlockType.Water)
                        return true;

                    // Inside the box only the top and bottom layers matter; jump straight to the bottom
                    if (!wall && by == maxY + 1)
                        by = minY;
                }
            }
        }

        return false;
    }

    private void CarveBlock(int x, int y, int z)
    {
        int localX = x - mChunkMinX;
        int localZ = z - mChunkMinZ;

        var block = mTargetChunk!.GetBlock(localX, y, localZ);
        if (block is not (BlockType.Stone or BlockType.Dirt or BlockType.Grass))
            return;

        bool wasGrass = block == BlockType.Grass;

        // SetBlockGenerating, since SetBlock's dirty marking isn't safe on a worker thread
        mTargetChunk.SetBlockGenerating(localX, y, localZ, BlockType.Air);

        // Carving away grass exposes dirt below, which becomes the new grass surface
        if (wasGrass && y > 0 && mTargetChunk.GetBlock(localX, y - 1, localZ) == BlockType.Dirt)
        {
            mTargetChunk.SetBlockGenerating(localX, y - 1, localZ, BlockType.Grass);
        }
    }

    private static void Advance(ref float x, ref float y, ref float z, float yaw, float pitch, float speed = 1.0f)
    {
        x += MathF.Cos(yaw) * MathF.Cos(pitch) * speed;
        y += MathF.Sin(pitch) * speed;
        z += MathF.Sin(yaw) * MathF.Cos(pitch) * speed;
    }

    private static void Wobble(Random rng, ref float yaw, ref float pitch, float yawAmount, float pitchAmount, float pitchClamp)
    {
        yaw += RandFloat(rng) * yawAmount;
        pitch += RandFloat(rng) * pitchAmount;
        pitch = Math.Clamp(pitch, -pitchClamp, pitchClamp);
    }

    private static float RandFloat(Random rng) => (float)(rng.NextDouble() - 0.5) * 2.0f;
    private static float RandFloat01(Random rng) => (float)rng.NextDouble();
    private static float RandAngle(Random rng) => RandFloat01(rng) * MathF.PI * 2.0f;
    private static int HashSeed(int worldSeed, int cx, int cz)
    {
        unchecked
        {
            int h = worldSeed ^ (int)0x3C6EF372;
            h = (h ^ cx * (int)0x27D4EB2F) * 16777619;
            h = (h ^ cz * (int)0x165667B1) * 16777619;
            return h ^ (h >> 16);
        }
    }
}
