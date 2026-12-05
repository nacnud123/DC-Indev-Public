// Particles are client only, but shared code decides when to spawn them, so only spawning lives in Common

using DCI.Terrain;

namespace DCI.Particles;

/// <summary>The spawning side of the particle system; the client's ParticleSystem also updates and draws.</summary>
public interface IParticleSpawner
{
    /// <param name="metadata">The broken block's metadata, which wool needs for its colour.</param>
    void SpawnBlockBreakParticles(Vector3 blockPos, BlockType type, byte metadata = 0);

    void SpawnSmokeParticle(Vector3 position);
    void SpawnVoltiteSparkParticle(Vector3 position);

    void SpawnVoltiteDustParticle(Vector3 position, Vector3? color = null);
    
    void SpawnRainSplashParticle(Vector3 groundPos);
    void SpawnDeathPuff(Vector3 feet, float width, float height);

    void SpawnFlameParticle(Vector3 position);

    /// <summary>One water droplet; motion (blocks/s) is only used when purely horizontal.</summary>
    void SpawnSplashParticle(Vector3 position, Vector3 motion = default);

    void SpawnWaterEntrySplash(Vector3 position, float width, float surfaceY);

    void SpawnExplosionPuffs(Vector3 center, int radius);
    void SpawnTameParticles(Vector3 at, bool tamed);
    /// <param name="runsAlongX">Whether the portal's plane runs along X, so the particles drift out of its faces.</param>
    void SpawnPortalParticle(Vector3 blockPos, bool runsAlongX);
    void SpawnLavaSpark(Vector3 blockPos);
    void SpawnNoteParticle(Vector3 blockPos, int note);
    void SpawnBubbles(Vector3 at, int count);
}

/// <summary>Discards spawn requests. Used by the dedicated server, which has no particles.</summary>
public sealed class NullParticleSpawner : IParticleSpawner
{
    public void SpawnBlockBreakParticles(Vector3 blockPos, BlockType type, byte metadata = 0)
    {
    }

    public void SpawnSmokeParticle(Vector3 position)
    {
    }

    public void SpawnVoltiteSparkParticle(Vector3 position)
    {
    }

    public void SpawnVoltiteDustParticle(Vector3 position, Vector3? color = null)
    {
    }

    public void SpawnRainSplashParticle(Vector3 groundPos)
    {
    }

    public void SpawnFlameParticle(Vector3 position)
    {
    }

    public void SpawnSplashParticle(Vector3 position, Vector3 motion = default)
    {
    }

    public void SpawnWaterEntrySplash(Vector3 position, float width, float surfaceY)
    {
    }
    
    public void SpawnDeathPuff(Vector3 feet, float width, float height)
    {
    }

    public void SpawnExplosionPuffs(Vector3 center, int radius)
    {
    }

    public void SpawnTameParticles(Vector3 at, bool tamed)
    {
    }

    public void SpawnPortalParticle(Vector3 blockPos, bool runsAlongX)
    {
    }

    public void SpawnLavaSpark(Vector3 blockPos)
    {
    }

    public void SpawnNoteParticle(Vector3 blockPos, int note)
    {
    }

    public void SpawnBubbles(Vector3 at, int count)
    {
    }
}