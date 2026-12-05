namespace DCI.Terrain;

public enum BiomeType : byte
{
    Rainforest,
    Swampland,
    SeasonalForest,
    Forest,
    Savanna,
    Shrubland,
    Taiga,
    Desert,
    Plains,
    IceDesert,
    Tundra
}

public sealed class BiomeSampler
{
    private readonly FastNoiseLite mTemperature, mHumidity, mFray;

    private const int LOOKUP_SIZE = 64;
    private static readonly BiomeType[,] sLookup = BuildLookup();

    public BiomeSampler(int seed)
    {
        mTemperature = Field(seed + 100, 1f / 720f, 4);
        mHumidity = Field(seed + 200, 1f / 480f, 4);
        mFray = Field(seed + 300, 1f / 40f, 2);
    }

    private static FastNoiseLite Field(int seed, float frequency, int octaves)
    {
        var n = new FastNoiseLite(seed);
        n.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
        n.SetFractalType(FastNoiseLite.FractalType.FBm);
        n.SetFractalOctaves(octaves);
        n.SetFrequency(frequency);
        return n;
    }

    /// <summary>FBm bunches up around zero; this stretches it so both ends of the 0 to 1 range turn up</summary>
    private static double Spread(float n) => 0.5 + 0.5 * Math.Tanh(n * 2.4);

    public (double temp, double humid) GetClimate(int wx, int wz)
    {
        double fray = mFray.GetNoise(wx, wz) * 0.04;
        double temp = Math.Clamp(Spread(mTemperature.GetNoise(wx, wz)) + fray, 0.0, 1.0);
        double humid = Math.Clamp(Spread(mHumidity.GetNoise(wx, wz)) - fray, 0.0, 1.0);
        return (temp, humid);
    }

    public BiomeType GetBiome(int wx, int wz) => Sample(wx, wz).biome;

    public (BiomeType biome, double temp, double humid) Sample(int wx, int wz)
    {
        var (temp, humid) = GetClimate(wx, wz);
        int ti = Math.Clamp((int)(temp * (LOOKUP_SIZE - 1)), 0, LOOKUP_SIZE - 1);
        int hi = Math.Clamp((int)(humid * (LOOKUP_SIZE - 1)), 0, LOOKUP_SIZE - 1);
        return (sLookup[ti, hi], temp, humid);
    }

    private static BiomeType[,] BuildLookup()
    {
        var table = new BiomeType[LOOKUP_SIZE, LOOKUP_SIZE];
        for (int ti = 0; ti < LOOKUP_SIZE; ti++)
        {
            for (int hi = 0; hi < LOOKUP_SIZE; hi++)
            {
                table[ti, hi] = Classify(ti / (double)(LOOKUP_SIZE - 1), hi / (double)(LOOKUP_SIZE - 1));
            }
        }
        return table;
    }

    private static BiomeType Classify(double temp, double humid)
    {
        if (temp < 0.14)
            return humid < 0.4 ? BiomeType.IceDesert : BiomeType.Tundra;

        if (temp < 0.27)
            return humid < 0.35 ? BiomeType.Plains : BiomeType.Taiga;

        if (temp > 0.8)
            return humid < 0.4 ? BiomeType.Desert : humid < 0.72 ? BiomeType.Savanna : BiomeType.Rainforest;

        return humid < 0.2 ? BiomeType.Plains
            : humid < 0.35 ? BiomeType.Shrubland
            : humid < 0.65 ? BiomeType.Forest
            : humid < 0.85 ? BiomeType.SeasonalForest
            : BiomeType.Swampland;
    }
}
