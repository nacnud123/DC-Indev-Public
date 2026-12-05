using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Terrain.Blocks.Food;
using DCI.Terrain.Blocks.Interaction;
using DCI.Terrain.Blocks.Voltite;

namespace DCI.GameEntity;

/// <summary>Entity physics against blocks: swept box collision per axis, step up and sneak edge protection, per tick.</summary>
public static class Physics
{
    public const float GRAVITY = 32f;
    public const float TERMINAL_VEL = 78.4f;
    public const float JUMP_VEL = 9f;
    public const float NORMAL_SLIPPERINESS = 0.6f;
    public const float PLACEMENT_LIFT = 0.25f;

    public static float Grip(BlockType ground) =>
        (1f - BlockRegistry.GetSlipperiness(ground)) / (1f - NORMAL_SLIPPERINESS);

    private const float
        COLLISION_EPSILON =
            0.0001f; // small buffer to avoid resting exactly flush with a surface (prevents jitter/tunneling from float precision)

    public const float STEP_HEIGHT = 0.5f;

    private const float SNEAK_PROBE_STEP = 0.05f;
    private const float SNEAK_MAX_DROP = 0.6f;

    /// <summary>Moves box by velocity with collision; Y first, so ground contact settles before X and Z slide against it.</summary>
    public static Vector3 MoveWithCollision(World world, Aabb box, Vector3 velocity, float stepHeight = 0f,
        bool sneaking = false)
    {
        var searchBox = box.Expand(velocity);
        if (stepHeight > 0)
            searchBox = searchBox.Expand(new Vector3(0, stepHeight, 0));
        if (sneaking)
            searchBox = searchBox.Expand(new Vector3(0, -1f,
                0));

        var blocks = GetCollidingBlocks(world, searchBox);

        if (sneaking)
        {
            ApplyLedgeProtection(box, blocks, ref velocity);
        }

        // Done first because vertical collisions are the most important to gravity
        velocity.Y = ResolveAxis(box, blocks, velocity.Y, 1);
        box = box.Offset(new Vector3(0, velocity.Y, 0));

        // X is resolved against the box already moved by Y
        float normalX = ResolveAxis(box, blocks, velocity.X, 0);
        var boxAfterX = box.Offset(new Vector3(normalX, 0, 0));
        // Z is resolved against the box already moved by X
        float normalZ = ResolveAxis(boxAfterX, blocks, velocity.Z, 2);

        // Only step when nothing in this tick's path is taller than a step, so stairs climb but fences stay solid
        var path = box.Expand(new Vector3(velocity.X, stepHeight, velocity.Z));
        bool tallObstacleNearby = blocks.Exists(b =>
            b.Max.Y - box.Min.Y > stepHeight + COLLISION_EPSILON && b.Intersects(path));

        if (stepHeight > 0 && !tallObstacleNearby &&
            (MathF.Abs(normalX) < MathF.Abs(velocity.X) - COLLISION_EPSILON ||
             MathF.Abs(normalZ) < MathF.Abs(velocity.Z) - COLLISION_EPSILON))
        {
            float up = ResolveAxis(box, blocks, stepHeight, 1);
            var steppedBox = box.Offset(new Vector3(0, up, 0));

            float stepX = ResolveAxis(steppedBox, blocks, velocity.X, 0);
            steppedBox = steppedBox.Offset(new Vector3(stepX, 0, 0));
            float stepZ = ResolveAxis(steppedBox, blocks, velocity.Z, 2);
            steppedBox = steppedBox.Offset(new Vector3(0, 0, stepZ));

            float down = ResolveAxis(steppedBox, blocks, -up, 1);

            // Only take the stepped path if it gets further horizontally than the flat one
            if (stepX * stepX + stepZ * stepZ > normalX * normalX + normalZ * normalZ)
                return new Vector3(stepX, velocity.Y + up + down, stepZ);
        }

        velocity.X = normalX;
        velocity.Z = normalZ;

        // No step down snapping: walking down stairs is a series of small falls

        return velocity;
    }

    /// <summary>Sneak edge protection: shrinks horizontal movement in small steps while it would end over open air.</summary>
    private static void ApplyLedgeProtection(Aabb box, List<Aabb> blocks, ref Vector3 velocity)
    {
        while (velocity.X != 0f && !CollidesAt(box, blocks, velocity.X, -SNEAK_MAX_DROP, 0f))
        {
            if (velocity.X < SNEAK_PROBE_STEP && velocity.X >= -SNEAK_PROBE_STEP)
                velocity.X = 0f;
            else if (velocity.X > 0f)
                velocity.X -= SNEAK_PROBE_STEP;
            else
                velocity.X += SNEAK_PROBE_STEP;
        }

        while (velocity.Z != 0f && !CollidesAt(box, blocks, 0f, -SNEAK_MAX_DROP, velocity.Z))
        {
            if (velocity.Z < SNEAK_PROBE_STEP && velocity.Z >= -SNEAK_PROBE_STEP)
                velocity.Z = 0f;
            else if (velocity.Z > 0f)
                velocity.Z -= SNEAK_PROBE_STEP;
            else
                velocity.Z += SNEAK_PROBE_STEP;
        }

        // Diagonal: each axis alone may find ground while the corner they reach together is open
        while (velocity.X != 0f && velocity.Z != 0f && !CollidesAt(box, blocks, velocity.X, -SNEAK_MAX_DROP, velocity.Z))
        {
            if (velocity.X < SNEAK_PROBE_STEP && velocity.X >= -SNEAK_PROBE_STEP)
                velocity.X = 0f;
            else if (velocity.X > 0f)
                velocity.X -= SNEAK_PROBE_STEP;
            else
                velocity.X += SNEAK_PROBE_STEP;

            if (velocity.Z < SNEAK_PROBE_STEP && velocity.Z >= -SNEAK_PROBE_STEP)
                velocity.Z = 0f;
            else if (velocity.Z > 0f)
                velocity.Z -= SNEAK_PROBE_STEP;
            else
                velocity.Z += SNEAK_PROBE_STEP;
        }
    }

    private static bool CollidesAt(Aabb box, List<Aabb> blocks, float dx, float dy, float dz)
    {
        var probe = box.Offset(new Vector3(dx, dy, dz));
        foreach (var block in blocks)
        {
            if (probe.Intersects(block))
                return true;
        }

        return false;
    }

    private static bool IsOnGround(World? _ignored, Aabb box, List<Aabb> blocks)
    {
        Aabb below = box.Offset(new Vector3(0, -0.01f, 0));
        foreach (var block in blocks)
        {
            if (below.Intersects(block))
                return true;
        }

        return false;
    }

    public static bool IsOnGround(World world, Aabb box)
    {
        Aabb below = box.Offset(new Vector3(0, -0.01f, 0));

        foreach (var block in GetCollidingBlocks(world, below))
        {
            if (below.Intersects(block))
                return true;
        }

        return false;
    }

    /// <summary>Clamps velocity on one axis against blocks overlapping the box on the other two, stopping COLLISION_EPSILON short</summary>
    public static bool IsClear(World world, Aabb box)
    {
        foreach (var block in GetCollidingBlocks(world, box))
        {
            if (box.Intersects(block))
                return false;
        }

        return true;
    }

    public static bool CanLiftOnto(World world, Aabb box, float topY)
    {
        float depth = topY - box.Min.Y;
        return depth > 0f && depth <= PLACEMENT_LIFT &&
               IsClear(world, box.Offset(new Vector3(0, depth + COLLISION_EPSILON, 0)));
    }

    public static bool TryLiftOutOfGround(World world, Aabb box, out float lift)
    {
        lift = 0f;
        foreach (var block in GetCollidingBlocks(world, box))
        {
            if (!box.Intersects(block))
                continue;

            float depth = block.Max.Y - box.Min.Y;
            if (depth > PLACEMENT_LIFT)
                return false;

            lift = MathF.Max(lift, depth);
        }

        if (lift <= 0f)
            return false;

        lift += COLLISION_EPSILON;
        return IsClear(world, box.Offset(new Vector3(0, lift, 0)));
    }

    private static float ResolveAxis(Aabb box, List<Aabb> blocks, float vel, int axis)
    {
        // axis is 0 for X, 1 for Y, 2 for Z; a block only blocks an axis if the box overlaps it on the other two
        foreach (var block in blocks)
        {
            bool overlaps = axis switch
            {
                0 => box.Min.Y < block.Max.Y && box.Max.Y > block.Min.Y && box.Min.Z < block.Max.Z &&
                     box.Max.Z > block.Min.Z,
                1 => box.Min.X < block.Max.X && box.Max.X > block.Min.X && box.Min.Z < block.Max.Z &&
                     box.Max.Z > block.Min.Z,
                2 => box.Min.X < block.Max.X && box.Max.X > block.Min.X && box.Min.Y < block.Max.Y &&
                     box.Max.Y > block.Min.Y,
                _ => false
            };

            if (!overlaps)
                continue;

            float boxMin = axis == 0 ? box.Min.X : axis == 1 ? box.Min.Y : box.Min.Z;
            float boxMax = axis == 0 ? box.Max.X : axis == 1 ? box.Max.Y : box.Max.Z;
            float blkMin = axis == 0 ? block.Min.X : axis == 1 ? block.Min.Y : block.Min.Z;
            float blkMax = axis == 0 ? block.Max.X : axis == 1 ? block.Max.Y : block.Max.Z;

            if (vel > 0 && boxMax <= blkMin)
                vel = MathF.Min(vel, MathF.Max(0, blkMin - boxMax - COLLISION_EPSILON));
            else if (vel < 0 && boxMin >= blkMax)
                vel = MathF.Max(vel, MathF.Min(0, blkMax - boxMin + COLLISION_EPSILON));
        }

        return vel;
    }

    /// <summary>Reused buffer to avoid an allocation per query; not thread safe, physics runs on the tick thread</summary>
    private static readonly List<Aabb> sBlockBuffer = new(32);

    private static readonly List<Aabb> sProbeBuffer = new(4);

    public static float? CollisionHeight(World world, int x, int y, int z)
    {
        sProbeBuffer.Clear();
        BlockRegistry.Get(world.GetBlock(x, y, z)).AddCollisionBoxes(world, x, y, z, sProbeBuffer);
        if (sProbeBuffer.Count == 0)
            return null;

        float top = float.MinValue;
        foreach (var box in sProbeBuffer)
        {
            top = MathF.Max(top, box.Max.Y);
        }

        return top - y;
    }

    private static List<Aabb> GetCollidingBlocks(World world, Aabb search)
    {
        sBlockBuffer.Clear();
        var result = sBlockBuffer;
        int minX = (int)MathF.Floor(search.Min.X), maxX = (int)MathF.Floor(search.Max.X);
        // One extra cell below, since a block's box can reach above its own cell (fences are 1.5 tall)
        int minY = (int)MathF.Floor(search.Min.Y) - 1, maxY = (int)MathF.Floor(search.Max.Y);
        int minZ = (int)MathF.Floor(search.Min.Z), maxZ = (int)MathF.Floor(search.Max.Z);

        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    BlockRegistry.Get(world.GetBlock(x, y, z)).AddCollisionBoxes(world, x, y, z, result);
                }
            }
        }

        return result;
    }
}