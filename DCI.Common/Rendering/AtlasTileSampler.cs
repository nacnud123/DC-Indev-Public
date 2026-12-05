namespace DCI.Rendering;

/// <summary>Copies one atlas tile into its own RGBA buffer, as the background a live icon draws on.</summary>
public static class AtlasTileSampler
{
    public static byte[]? CopyTile(bool itemAtlas, int tileX, int tileY)
    {
        var atlas = RenderBackend.Current.GetAtlasRgba(itemAtlas);
        if (atlas == null)
            return null;

        var (rgba, tilePixels, atlasTiles) = atlas.Value;
        int atlasPixels = tilePixels * atlasTiles;
        var outPixels = new byte[tilePixels * tilePixels * 4];

        int startX = tileX * tilePixels;
        int startY = tileY * tilePixels;

        for (int y = 0; y < tilePixels; y++)
        {
            int srcRowStart = ((startY + y) * atlasPixels + startX) * 4;
            int dstRowStart = y * tilePixels * 4;
            Array.Copy(rgba, srcRowStart, outPixels, dstRowStart, tilePixels * 4);
        }

        return outPixels;
    }
}
