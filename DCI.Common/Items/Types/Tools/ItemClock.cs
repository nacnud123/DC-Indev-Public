using DCI.Core;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Utils;

namespace DCI.Items;

public class ItemClock : Item
{
    public override ItemType Type => ItemType.Clock;
    public override string Name => "Clock";
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(13, 1);
    public override int MaxStackSize => 64;

    private const string DIAL_PATH = "Resources/Misc/dial.png";
    private const int TILE_X = 13, TILE_Y = 1;
    private const int SIZE = 16;

    private byte[]? mDialPixels;
    private int mDialSize;
    private byte[]? mBackground;
    private AngleSpring mSpring;

    public void Reset() => (mDialPixels, mBackground) = (null, null);

    public void Tick()
    {
        if (mDialPixels == null && RenderBackend.Current.LoadImageRgba(DIAL_PATH) is { } dial)
            (mDialPixels, mDialSize) = (dial.Rgba, dial.Width);
        // The clock's frame art, copied once; magenta marker pixels show where the dial appears
        mBackground ??= AtlasTileSampler.CopyTile(itemAtlas: true, TILE_X, TILE_Y);

        // Follows the time of day; plus 0.5 lines the dial's sun side up with noon
        double target = -(GameContext.Current!.TimeOfDay + 0.5) * Math.PI * 2.0;
        if (GameContext.Current.GetWorld.IsNether)
            target = Random.Shared.NextDouble() * Math.PI * 2.0;
        mSpring.Step(target);

        var pixels = mBackground != null && mDialPixels != null
            ? ComposeIcon(mBackground, mDialPixels, mDialSize, mSpring.Angle)
            : mBackground != null ? (byte[])mBackground.Clone() : new byte[SIZE * SIZE * 4];

        RenderBackend.Current.UpdateAtlasRegion(itemAtlas: true, TILE_X, TILE_Y, pixels);
    }

    /// <summary>Replaces each magenta marker pixel with the rotated dial.png, shaded by the marker's brightness; the frame stays.
    /// The frame and dial can each be any size, since a texture pack may draw either at a higher resolution.</summary>
    private static byte[] ComposeIcon(byte[] background, byte[] dial, int dialSize, double angle)
    {
        var outPixels = (byte[])background.Clone();
        double sin = Math.Sin(angle), cos = Math.Cos(angle);
        int size = (int)Math.Sqrt(background.Length / 4);

        for (int i = 0; i < size * size; i++)
        {
            int idx = i * 4;
            byte r = background[idx], g = background[idx + 1], b = background[idx + 2];

            if (r != b || g != 0 || b == 0)
                continue;

            int px = i % size, py = i / size;

            // Offset from the icon's centre, from minus to plus 0.5; rows run bottom up like the atlas
            double dx = -(px / (size - 1.0) - 0.5);
            double dy = -(py / (size - 1.0) - 0.5);

            double sx = (dx * cos + dy * sin + 0.5) * dialSize;
            double sy = (dy * cos - dx * sin + 0.5) * dialSize;

            int ix = ((int)sx % dialSize + dialSize) % dialSize;
            int iy = ((int)sy % dialSize + dialSize) % dialSize;
            int srcIdx = (iy * dialSize + ix) * 4;

            int brightness = r; // the marker pixel's own R value (255 or 204) used as a uniform tint
            outPixels[idx + 0] = (byte)(dial[srcIdx + 0] * brightness / 255);
            outPixels[idx + 1] = (byte)(dial[srcIdx + 1] * brightness / 255);
            outPixels[idx + 2] = (byte)(dial[srcIdx + 2] * brightness / 255);
            outPixels[idx + 3] = dial[srcIdx + 3];
        }

        return outPixels;
    }
}
