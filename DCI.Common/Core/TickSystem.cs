namespace DCI.Core;

/// <summary>Fixed timestep accumulator: game logic ticks 20 times a second, independent of the frame rate.</summary>
public class TickSystem
{
    public const int TPS = 20;
    public const float TICK_DURATION = 1f / TPS;

    private float mAccumulator;

    /// <summary>Adds this frame's time and returns how many whole ticks to run, at most 10 so a long stall can't spiral.</summary>
    public int Accumulate(float deltaTime)
    {
        mAccumulator += deltaTime;
        int ticks = 0;

        while (mAccumulator >= TICK_DURATION)
        {
            mAccumulator -= TICK_DURATION;
            ticks++;
        }

        return Math.Min(ticks, 10);
    }

    public float GetPartialTick() => mAccumulator / TICK_DURATION;
}