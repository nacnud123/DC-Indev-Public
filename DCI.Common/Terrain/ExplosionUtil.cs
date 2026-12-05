using DCI.Core;
using DCI.GameEntity;
using DCI.Net;
using DCI.Terrain.Blocks;

namespace DCI.Terrain;

/// <summary>Explosions for TNT, the Stalker, fireballs and beds: rays push out until the blocks they cross soak them up, then entities are hurt by how much of them the blast can reach</summary>
public static class ExplosionUtil
{
    private const int RAY_COUNT = 1200;

    private const float RAY_STEP = 0.3f;

    private const float AIR_FALLOFF = 0.75f;

    private const float BASE_RESISTANCE = 0.3f;

    private const float RAY_JITTER = 0.3f;

    private const float DROP_CHANCE = 0.3f;

    private const float ENTITY_REACH = 2f;

    private const float DAMAGE_PER_SIZE = 8f;

    private const float KNOCKBACK = 20f;

    private const int EXPOSURE_SAMPLES = 3;

    private static readonly Vector3[] RayDirections = BuildRayDirections();

    /// <summary>Golden angle spiral, so coverage is even with no clumping at the poles</summary>
    private static Vector3[] BuildRayDirections()
    {
        var dirs = new Vector3[RAY_COUNT];
        float golden = MathF.PI * (3f - MathF.Sqrt(5f));

        for (int i = 0; i < RAY_COUNT; i++)
        {
            float y = 1f - 2f * (i + 0.5f) / RAY_COUNT;
            float r = MathF.Sqrt(1f - y * y);
            float theta = golden * i;
            dirs[i] = new Vector3(MathF.Cos(theta) * r, y, MathF.Sin(theta) * r);
        }

        return dirs;
    }

    /// <summary>Size is the blast's strength: TNT is 4, a Stalker 3. Source is left unhurt.</summary>
    public static void Trigger(World world, Vector3 center, float size, Entity? source = null)
    {
        GameContext.Current?.AudioManager.PlayAudio("Resources/Audio/TNTExpload.ogg", GameContext.Current.AudioManager.SfxVol);

        var cell = new Vector3i((int)MathF.Floor(center.X), (int)MathF.Floor(center.Y), (int)MathF.Floor(center.Z));
        GameContext.Current?.PlayEffect(EffectId.ExplosionPuffs, cell, (int)MathF.Ceiling(size));

        var random = GameContext.Current?.GameRandom ?? Random.Shared;

        // Entities first, so the blocks about to go still shelter whoever is behind them
        var destroyed = FindDestroyedBlocks(world, center, size, random);
        HurtEntities(world, center, size, source);
        RemoveBlocks(world, destroyed, random);
    }

    private static HashSet<Vector3i> FindDestroyedBlocks(World world, Vector3 center, float size, Random random)
    {
        var destroyed = new HashSet<Vector3i>();

        foreach (var dir in RayDirections)
        {
            float strength = size * (1f + (random.NextSingle() * 2f - 1f) * RAY_JITTER);
            var p = center;

            while (strength > 0f)
            {
                int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y), z = (int)MathF.Floor(p.Z);
                var type = world.GetBlock(x, y, z);

                if (type != BlockType.Air)
                {
                    var def = BlockRegistry.Get(type);
                    strength -= (def.BlastResistance + BASE_RESISTANCE) * RAY_STEP;

                    if (strength > 0f && !def.IsFluid)
                    {
                        destroyed.Add(new Vector3i(x, y, z));
                    }
                }

                p += dir * RAY_STEP;
                strength -= AIR_FALLOFF * RAY_STEP;
            }
        }

        return destroyed;
    }

    private static void HurtEntities(World world, Vector3 center, float size, Entity? source)
    {
        // Players are held in their own list, not world.Entities, so they need a separate pass
        foreach (var player in world.Players)
        {
            HurtEntity(world, player, center, size);
        }

        for (int i = 0; i < world.Entities.Count; i++)
        {
            var entity = world.Entities[i];
            if (entity != source)
            {
                HurtEntity(world, entity, center, size);
            }
        }
    }

    private static void HurtEntity(World world, Entity? entity, Vector3 center, float size)
    {
        if (entity is not { IsAlive: true })
            return;

        float reach = size * ENTITY_REACH;
        var delta = entity.Position + new Vector3(0f, entity.Height * 0.5f, 0f) - center;
        float dist = delta.Length();

        if (dist > reach)
            return;

        float impact = (1f - dist / reach) * Exposure(world, center, entity.GetBoundingBox());
        if (impact <= 0f)
            return;

        entity.TakeDamage((int)(impact * (1f + impact) * DAMAGE_PER_SIZE * size) + 1);

        var away = dist > 0.01f ? delta / dist : Vector3.UnitY;
        entity.Velocity += away * impact * KNOCKBACK;
    }

    private static float Exposure(World world, Vector3 center, Aabb box)
    {
        var span = box.Max - box.Min;
        int clear = 0, total = 0;

        for (int i = 0; i < EXPOSURE_SAMPLES; i++)
        {
            for (int j = 0; j < EXPOSURE_SAMPLES; j++)
            {
                for (int k = 0; k < EXPOSURE_SAMPLES; k++)
                {
                    var point = box.Min + span * new Vector3(i, j, k) / (EXPOSURE_SAMPLES - 1);
                    var toPoint = point - center;
                    float len = toPoint.Length();
                    total++;

                    if (len < 0.01f || world.RaycastBlocksOnly(center, toPoint, len, solidOnly: true).Distance >= len)
                        clear++;
                }
            }
        }

        return (float)clear / total;
    }

    private static void RemoveBlocks(World world, HashSet<Vector3i> destroyed, Random random)
    {
        foreach (var p in destroyed)
        {
            // Checked again: breaking one half of a door or bed already took the other
            var type = world.GetBlock(p.X, p.Y, p.Z);
            if (type == BlockType.Air)
                continue;

            if (type == BlockType.TNT)
            {
                BlockTNT.IgniteFromBlast(world, p.X, p.Y, p.Z, random);
                continue;
            }

            byte meta = (byte)world.GetMetadata(p.X, p.Y, p.Z);

            // Metadata too, like every other break: without it debris is tinted as metadata 0 (wool always white)
            GameContext.Current?.ParticleSystem?.SpawnBlockBreakParticles(new Vector3(p.X, p.Y, p.Z), type, meta);
            world.SetBlock(p.X, p.Y, p.Z, BlockType.Air);

            if (random.NextSingle() < DROP_CHANCE)
            {
                world.DropBlockItem(p.X, p.Y, p.Z, type, meta);
            }
        }
    }
}
