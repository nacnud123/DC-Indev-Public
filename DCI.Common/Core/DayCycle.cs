namespace DCI.Core;

/// <summary>Time of day curves; timeOfDay runs 0 to 1, with 0 at sunrise.</summary>
public static class DayCycle
{
    public static float CelestialAngle(float timeOfDay)
    {
        float f = timeOfDay - 0.25f;
        if (f < 0f) f += 1f;
        if (f > 1f) f -= 1f;

        float eased = 1f - (MathF.Cos(f * MathF.PI) + 1f) / 2f;
        return f + (eased - f) / 3f;
    }

    public static float SkyBrightness(float timeOfDay) =>
        Math.Clamp(MathF.Cos(CelestialAngle(timeOfDay) * MathF.PI * 2f) * 2f + 0.5f, 0f, 1f);

    public static int SkyDarkening(float timeOfDay, float rain = 0f, float thunder = 0f)
    {
        float light = SkyBrightness(timeOfDay);
        light *= 1f - rain * 5f / 16f;
        light *= 1f - thunder * 5f / 16f;
        return (int)((1f - light) * 11f);
    }
}
