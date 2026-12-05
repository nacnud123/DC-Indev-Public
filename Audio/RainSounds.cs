using DCI.Core;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.Audio;

/// <summary>Plays rain clips at nearby rained on columns; muffled under a roof.</summary>
public sealed class RainSounds
{
    private const int RADIUS = 10;
    private const float RANGE = 16f;

    private readonly Random mRandom = new();
    private int mCounter;

    /// <summary>Call once per tick; strength is rain strength in [0,1].</summary>
    public void Tick(AudioManager audio, World world, Vector3 eye, float strength)
    {
        if (!GameSettings.UseFancyGraphics)
            strength /= 2f;
        if (strength <= 0f)
            return;

        int px = (int)MathF.Floor(eye.X), py = (int)MathF.Floor(eye.Y), pz = (int)MathF.Floor(eye.Z);
        int hits = 0;
        Vector3 soundPos = default;

        for (int i = 0; i < (int)(100f * strength * strength); i++)
        {
            int x = px + mRandom.Next(RADIUS) - mRandom.Next(RADIUS);
            int z = pz + mRandom.Next(RADIUS) - mRandom.Next(RADIUS);
            int top = TopSolidOrLiquid(world, x, z);

            if (top < 0 || top > py + RADIUS || top < py - RADIUS)
                continue;
            if (!WeatherSystem.IsPrecipAt(world, x, z) || WeatherSystem.IsSnowingAt(world, x, z))
                continue;
            if (world.GetBlock(x, top - 1, z) == BlockType.Lava)
                continue;

            // Reservoir sampling: every hit equally likely to be played
            if (mRandom.Next(++hits) == 0)
                soundPos = new Vector3(x + (float)mRandom.NextDouble(), top + .1f, z + (float)mRandom.NextDouble());
        }

        if (hits == 0 || mRandom.Next(3) >= mCounter++)
            return;
        mCounter = 0;

        bool muffled = TopSolidOrLiquid(world, px, pz) > py;
        float volume = muffled ? .1f : .2f;
        float pitch = muffled ? .5f : 1f;

        float falloff = Math.Max(0f, 1f - Vector3.Distance(soundPos, eye) / RANGE);
        int vol = (int)MathF.Round(audio.SfxVol * volume * falloff);
        if (vol > 0)
        {
            audio.PlayAudio($"Resources/Audio/Weather/rain{mRandom.Next(1, 5)}.ogg", vol, false, pitch);
        }
    }

    private static int TopSolidOrLiquid(World world, int x, int z)
    {
        for (int y = Chunk.HEIGHT - 1; y > 0; y--)
        {
            var block = BlockRegistry.Get(world.GetBlock(x, y, z));
            if (block.IsSolid || block.IsFluid)
                return y + 1;
        }

        return -1;
    }
}