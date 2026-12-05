namespace DCI.Rendering;

/// <summary>A tile's own colours, darkest first, each band sized by how much of the tile it covers</summary>
public sealed class AtlasPalette
{
    private readonly (byte R, byte G, byte B)[] mColors;
    private readonly float[] mBandEnds;

    private AtlasPalette((byte R, byte G, byte B)[] colors, float[] bandEnds)
    {
        mColors = colors;
        mBandEnds = bandEnds;
    }

    /// <summary>Reads the PNG's copy of the tile, so a tile repainted on the GPU still gives its drawn colours</summary>
    public static AtlasPalette FromTile(int tileX, int tileY, params (byte R, byte G, byte B)[] fallback)
    {
        var counts = new Dictionary<(byte R, byte G, byte B), int>();
        if (RenderBackend.Current.GetAtlasRgba(itemAtlas: false) is { } atlas)
        {
            int tp = atlas.TilePixels, stride = atlas.AtlasTiles * tp;
            for (int y = 0; y < tp; y++)
            {
                for (int x = 0; x < tp; x++)
                {
                    int i = ((tileY * tp + y) * stride + tileX * tp + x) * 4;
                    if (atlas.Rgba[i + 3] == 0)
                        continue;

                    var key = (atlas.Rgba[i], atlas.Rgba[i + 1], atlas.Rgba[i + 2]);
                    counts[key] = counts.GetValueOrDefault(key) + 1;
                }
            }
        }

        if (counts.Count == 0)
        {
            foreach (var c in fallback)
            {
                counts[c] = 1;
            }
        }

        var ordered = counts.OrderBy(c => c.Key.R * 0.299f + c.Key.G * 0.587f + c.Key.B * 0.114f).ToArray();
        float total = ordered.Sum(c => c.Value), acc = 0f;
        return new AtlasPalette(ordered.Select(c => c.Key).ToArray(), ordered.Select(c => acc += c.Value / total).ToArray());
    }

    public (byte R, byte G, byte B) At(float t)
    {
        int band = 0;
        while (band < mBandEnds.Length - 1 && t >= mBandEnds[band])
        {
            band++;
        }
        return mColors[band];
    }
}
