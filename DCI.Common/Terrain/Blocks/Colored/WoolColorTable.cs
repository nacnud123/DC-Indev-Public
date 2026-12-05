namespace DCI.Terrain.Blocks;

public static class WoolColorTable
{
    private static readonly Vector3[] Colors =
    [
        new(0.95f, 0.95f, 0.95f), new(0.85f, 0.50f, 0.20f), new(0.70f, 0.30f, 0.70f), new(0.45f, 0.60f, 0.80f),
        new(0.90f, 0.80f, 0.20f), new(0.50f, 0.80f, 0.15f), new(0.95f, 0.65f, 0.70f), new(0.30f, 0.30f, 0.30f),
        new(0.60f, 0.60f, 0.60f), new(0.20f, 0.60f, 0.60f), new(0.50f, 0.25f, 0.65f), new(0.20f, 0.30f, 0.75f),
        new(0.40f, 0.25f, 0.15f), new(0.30f, 0.45f, 0.20f), new(0.75f, 0.20f, 0.20f), new(0.05f, 0.05f, 0.05f),
    ];

    public static Vector3 Get(byte metadata) => Colors[metadata & 15];
}