namespace DCI.Rendering;

public class FireAnimation
{
    private const int TILE_X = 2, TILE_Y = 9;
    private const int W = 16, H = 20;

    private static float[] sHeat = new float[W * H];
    private static float[] sNext = new float[W * H];
    private static readonly byte[] sPixels = new byte[W * W * 4];
    private static readonly Random sRng = new();

    private const float CUTOFF = 0.5f;
    private const float DITHER = 0.15f;
    private static readonly int[] Bayer = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];

    private static AtlasPalette? sPalette;

    public static void Reset() => sPalette = null;

    public static void Tick()
    {
        sPalette ??= AtlasPalette.FromTile(TILE_X, TILE_Y, (228, 114, 89));

        for (int x = 0; x < W; x++)
        {
            for (int y = 0; y < H; y++)
            {
                int count = 18;
                float sum = sHeat[x + (y + 1) % H * W] * count;
                for(int nx = x - 1; nx <= x + 1; nx++)
                {
                    for (int ny = y; ny <= y + 1; ny++)
                    {
                        if (nx >= 0 && ny >= 0 && nx < W && ny < H)
                            sum += sHeat[nx + ny * W];
                        count++;
                    }
                }

                sNext[x + y * W] = sum / (count * 1.06f);

                if (y >= H - 1)
                    sNext[x + y * W] = (float)(sRng.NextDouble() * sRng.NextDouble() * sRng.NextDouble() * 4.0 +
                                               sRng.NextDouble() * .1 + .2);
            }
        }

        (sHeat, sNext) = (sNext, sHeat);
        for(int x = 0; x < W; x++)
        {
            for (int y = 0; y < W; y++)
            {
                float f = Math.Clamp(sHeat[x + y * W] * 1.8f, 0f, 1f);

                int o = (x + (W - 1 - y) * W) * 4;
                if (f < CUTOFF)
                {
                    sPixels[o] = sPixels[o + 1] = sPixels[o + 2] = sPixels[o + 3] = 0;
                    continue;
                }

                float t = (f - CUTOFF) / (1f - CUTOFF) + (Bayer[(x & 3) + (y & 3) * 4] / 16f - 0.5f) * DITHER * 2f;
                var c = sPalette.At(t);
                sPixels[o] = c.R;
                sPixels[o + 1] = c.G;
                sPixels[o + 2] = c.B;
                sPixels[o + 3] = 255;
            }
        }
        
        RenderBackend.Current.UpdateAtlasRegion(itemAtlas:false, TILE_X, TILE_Y, sPixels);
    }
}