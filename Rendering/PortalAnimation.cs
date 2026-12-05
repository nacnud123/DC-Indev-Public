using DCI.Terrain.Blocks;

namespace DCI.Rendering;

/// <summary>Rising heat ripples in the portal tile's own colours, 32 frames built once and shown one per tick</summary>
public static class PortalAnimation
{
    private const int SIZE = 16, FRAMES = 32;
    private const float DITHER = 0.15f;
    private static readonly int[] Bayer = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];

    private static readonly (byte R, byte G, byte B)[] Fallback =
        [(48, 0, 6), (96, 6, 14), (150, 16, 18), (200, 40, 24), (235, 96, 48), (255, 176, 110)];

    private static byte[][]? sFrames;
    private static int sTick;

    public static void Reset() => sFrames = null;

    public static void Tick()
    {
        sFrames ??= BuildFrames(AtlasPalette.FromTile(BlockNetherPortal.TILE_X, BlockNetherPortal.TILE_Y, Fallback));
        sTick = (sTick + 1) % FRAMES;
        RenderBackend.Current.UpdateAtlasRegion(itemAtlas: false, BlockNetherPortal.TILE_X, BlockNetherPortal.TILE_Y, sFrames[sTick]);
    }

    private static byte[][] BuildFrames(AtlasPalette palette)
    {
        var rng = new Random(100);
        var frames = new byte[FRAMES][];
        const float TAU = MathF.PI * 2f;

        for (int f = 0; f < FRAMES; f++)
        {
            float t = f / (float)FRAMES;
            var px = frames[f] = new byte[SIZE * SIZE * 4];
            for (int x = 0; x < SIZE; x++)
            {
                for (int y = 0; y < SIZE; y++)
                {
                    float u = x / (float)SIZE, w = y / (float)SIZE;

                    // Whole cycles across the tile and the loop, so it tiles between blocks and never jumps
                    float rise = MathF.Sin(TAU * (2f * w + t) + 1.2f * MathF.Sin(TAU * (u + t)));
                    float drift = MathF.Sin(TAU * (2f * u - w + 2f * t));
                    float v = 0.5f + rise * 0.3f + drift * 0.15f + (rng.NextSingle() - 0.5f) * 0.1f;

                    float shade = Math.Clamp(v + (Bayer[(x & 3) + (y & 3) * 4] / 16f - 0.5f) * DITHER * 2f, 0f, 1f);
                    var c = palette.At(shade);

                    int o = (x + (SIZE - 1 - y) * SIZE) * 4;
                    px[o] = c.R;
                    px[o + 1] = c.G;
                    px[o + 2] = c.B;
                    px[o + 3] = (byte)(190 + shade * 65f);
                }
            }
        }

        return frames;
    }
}
