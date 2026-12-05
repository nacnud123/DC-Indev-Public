using DCI.GameEntity;
using DCI.Terrain.Blocks;
using DCI.Terrain.Blocks.Food;
using DCI.Terrain.Blocks.Interaction;
using DCI.Terrain.Blocks.Voltite;

namespace DCI.Terrain;

public partial class World
{
    private const float TORCH_SELECT_PADDING = 2f / 16f;

    public RaycastHit Raycast(Vector3 origin, Vector3 direction, float maxDist = 8f, bool solidOnly = false,
        bool includeFluids = false)
    {
        var blockHit = RaycastBlocks(origin, direction, maxDist, solidOnly, includeFluids);
        var entityHit = RaycastEntitiesInternal(origin, direction, maxDist);

        return entityHit.Distance < blockHit.Distance ? entityHit : blockHit;
    }

    public RaycastHit RaycastBlocksOnly(Vector3 origin, Vector3 direction, float maxDist, bool solidOnly = false)
    {
        return RaycastBlocks(origin, direction, maxDist, solidOnly);
    }

    private RaycastHit RaycastEntitiesInternal(Vector3 origin, Vector3 direction, float maxDistance)
    {
        var result = RaycastHit.Miss;

        foreach (var entity in mEntities)
        {
            if (!entity.IsPunchable)
                continue;

            if (entity.IsLookedAt(origin, direction, maxDistance, out float dist) && dist < result.Distance)
            {
                result = new RaycastHit()
                {
                    Type = RaycastHitType.Entity,
                    Distance = dist,
                    Entity = entity
                };
            }
        }

        return result;
    }

    /// <summary>Voxel traversal (Amanatides and Woo): steps one boundary at a time so every voxel on the ray is visited once</summary>
    private RaycastHit RaycastBlocks(Vector3 origin, Vector3 direction, float maxDist, bool solidOnly = false,
        bool includeFluids = false)
    {
        Vector3 dir = Vector3.Normalize(direction);
        Vector3i current = new((int)MathF.Floor(origin.X), (int)MathF.Floor(origin.Y), (int)MathF.Floor(origin.Z));
        Vector3i step = new(dir.X >= 0 ? 1 : -1, dir.Y >= 0 ? 1 : -1, dir.Z >= 0 ? 1 : -1);

        // Axes the ray doesn't move along get MaxValue so they never win the comparison below
        Vector3 tDelta = new(
            dir.X != 0 ? MathF.Abs(1f / dir.X) : float.MaxValue,
            dir.Y != 0 ? MathF.Abs(1f / dir.Y) : float.MaxValue,
            dir.Z != 0 ? MathF.Abs(1f / dir.Z) : float.MaxValue
        );

        Vector3 tMax = new(
            dir.X != 0 ? (dir.X > 0 ? current.X + 1 - origin.X : origin.X - current.X) * tDelta.X : float.MaxValue,
            dir.Y != 0 ? (dir.Y > 0 ? current.Y + 1 - origin.Y : origin.Y - current.Y) * tDelta.Y : float.MaxValue,
            dir.Z != 0 ? (dir.Z > 0 ? current.Z + 1 - origin.Z : origin.Z - current.Z) * tDelta.Z : float.MaxValue
        );

        float dist = 0;

        while (dist < maxDist)
        {
            var block = GetBlock(current.X, current.Y, current.Z);
            if (block != BlockType.Air && (includeFluids || !BlockRegistry.IsFluid(block)) &&
                (!solidOnly || BlockRegistry.IsSolid(block)))
            {
                var pos = new Vector3(current.X, current.Y, current.Z);

                var (minLocal, maxLocal) = BlockRegistry.Get(block).GetBounds(this, current.X, current.Y, current.Z);

                if (block is BlockType.Torch or BlockType.VoltiteTorchLit or BlockType.VoltiteTorchOff)
                {
                    ExpandAndClampLocalAabb(ref minLocal, ref maxLocal, TORCH_SELECT_PADDING);
                }

                var min = minLocal + pos;
                var max = maxLocal + pos;

                if (RayIntersectsAabb(origin, dir, min, max, out float hitDist, out int hitAxis) && hitDist <= maxDist)
                {
                    // Step back one cell along the axis actually crossed, opposite the ray's travel direction on that axis
                    Vector3i placePos = current;
                    if (hitAxis == 0) placePos.X -= step.X;
                    else if (hitAxis == 1) placePos.Y -= step.Y;
                    else placePos.Z -= step.Z;

                    return new RaycastHit()
                    {
                        Type = RaycastHitType.Block,
                        Distance = hitDist,
                        BlockPos = current,
                        PlacePos = placePos,
                        BlockType = block
                    };
                }
            }


            // Step across the axis with the smallest tMax, the next boundary the ray crosses
            if (tMax.X < tMax.Y && tMax.X < tMax.Z)
            {
                current.X += step.X;
                dist = tMax.X;
                tMax.X += tDelta.X;
            }
            else if (tMax.Y < tMax.Z)
            {
                current.Y += step.Y;
                dist = tMax.Y;
                tMax.Y += tDelta.Y;
            }
            else
            {
                current.Z += step.Z;
                dist = tMax.Z;
                tMax.Z += tDelta.Z;
            }
        }

        return RaycastHit.Miss;
    }

    private static void ExpandAndClampLocalAabb(ref Vector3 min, ref Vector3 max, float pad)
    {
        min -= new Vector3(pad);
        max += new Vector3(pad);

        min.X = Math.Clamp(min.X, 0f, 1f);
        min.Y = Math.Clamp(min.Y, 0f, 1f);
        min.Z = Math.Clamp(min.Z, 0f, 1f);

        max.X = Math.Clamp(max.X, 0f, 1f);
        max.Y = Math.Clamp(max.Y, 0f, 1f);
        max.Z = Math.Clamp(max.Z, 0f, 1f);
    }

    private static bool RayIntersectsAabb(Vector3 origin, Vector3 dir, Vector3 min, Vector3 max, out float hitDist, out int hitAxis)
    {
        float tmin = 0, tmax = float.MaxValue;
        hitDist = float.MaxValue;
        hitAxis = 0;

        if (!SlabIntersect(origin.X, dir.X, min.X, max.X, 0, ref tmin, ref tmax, ref hitAxis))
            return false;

        if (!SlabIntersect(origin.Y, dir.Y, min.Y, max.Y, 1, ref tmin, ref tmax, ref hitAxis))
            return false;

        if (!SlabIntersect(origin.Z, dir.Z, min.Z, max.Z, 2, ref tmin, ref tmax, ref hitAxis))
            return false;

        hitDist = tmin;
        return true;
    }

    private static bool SlabIntersect(float origin, float dir, float min, float max, int axis, ref float tmin, ref float tmax, ref int hitAxis)
    {
        // Ray parallel to this slab: "inside" only if the origin already lies within [min, max]
        if (MathF.Abs(dir) < 1e-6f)
            return origin >= min && origin <= max;

        float t1 = (min - origin) / dir;
        float t2 = (max - origin) / dir;

        if (t1 > t2) (t1, t2) = (t2, t1);

        if (t1 > tmin)
        {
            tmin = t1;
            hitAxis = axis;
        }
        tmax = MathF.Min(tmax, t2);

        return tmin <= tmax;
    }
}