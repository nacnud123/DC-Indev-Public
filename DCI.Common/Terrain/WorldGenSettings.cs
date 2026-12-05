namespace DCI.Terrain;

/// <summary>The Overworld's look or the Nether's: sky, fog and cloud colours, light ranges.</summary>
public enum WorldTheme
{
    Normal,
    Hell
}

/// <summary>Theme constants for generation and rendering, built once by Build.</summary>
public struct WorldGenSettings
{
    public WorldTheme Theme = WorldTheme.Normal;
    public readonly bool IsNether => Theme == WorldTheme.Hell;
    public float SkyBrightness;

    public int CloudHeight;
    public Vector3 CloudColor;

    public Vector3 DaySkyColor;
    public Vector3 DayFogColor;
    public int MinBlockLightLevel;
    public int MaxBlockLightLevel;

    public int MinSunLightLevel;
    public int MaxSunLightLevel;

    /// <summary>Default parameterless constructor required because the struct has field initializers.</summary>
    public WorldGenSettings() { }

    /// <summary>Builds WorldGenSettings for a theme index (cast to WorldTheme).</summary>
    public static WorldGenSettings Build(int themeIndex)
    {
        var s = new WorldGenSettings()
        {
            Theme = (WorldTheme)themeIndex,
        };

        switch (s.Theme)
        {
            case WorldTheme.Hell:
                s.SkyBrightness = 0.467f;
                
                // Murky red Nether fog, stored divided by NETHER_GLOW so it renders at (0.2, 0.03, 0.03)
                s.DaySkyColor = new Vector3(0.308f, 0.046f, 0.046f);
                s.DayFogColor = new Vector3(0.298f, 0.045f, 0.044f);
                
                s.MinBlockLightLevel = 0;
                s.MaxBlockLightLevel = Chunk.MAX_LIGHT;

                s.MinSunLightLevel = 0;
                s.MaxSunLightLevel = 11;

                s.CloudColor = new Vector3(0x21 / 255f, 0x0E / 255f, 0x00 / 255f);
                s.CloudHeight = Chunk.HEIGHT + 2;
                break;

            default:
                s.SkyBrightness = 1.0f;
                
                s.DaySkyColor = new Vector3(0.600f, 0.698f, 1.000f);
                s.DayFogColor = new Vector3(1.000f, 1.000f, 1.000f);

                s.MinBlockLightLevel = 0;
                s.MaxBlockLightLevel = Chunk.MAX_LIGHT;

                s.MinSunLightLevel = 0;
                s.MaxSunLightLevel = Chunk.MAX_LIGHT;

                s.CloudColor = new Vector3(1.0f, 1.0f, 1.0f);
                s.CloudHeight = Chunk.HEIGHT + 2;
                break;
        }

        return s;
    }
}