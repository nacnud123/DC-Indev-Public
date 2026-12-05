namespace DCI.Rendering;

/// <summary>Plots needle lines onto an RGBA buffer, such as the compass needle over its background tile.</summary>
public static class NeedleIcon
{
    public static byte[] Draw(int width, int height, (float Angle, float Length, (byte R, byte G, byte B) Color)[] needles)
    {
        var pixels = new byte[width * height * 4];
        DrawOnto(pixels, width, height, needles);
        return pixels;
    }

    public static void DrawOnto(byte[] pixels, int width, int height, (float Angle, float Length, (byte R, byte G, byte B) Color)[] needles)
    {
        float cx = width / 2f, cy = height / 2f;

        foreach (var (angle, length, color) in needles)
        {
            // Angle 0 points up; rows run bottom up like the atlas, so up is toward larger rows
            float dx = MathF.Sin(angle), dy = MathF.Cos(angle);
            int steps = Math.Max(1, (int)(length * 2f));

            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps * length;
                int px = (int)MathF.Round(cx + dx * t);
                int py = (int)MathF.Round(cy + dy * t);
                if ((uint)px >= (uint)width || (uint)py >= (uint)height)
                    continue;

                int idx = (py * width + px) * 4;
                pixels[idx] = color.R;
                pixels[idx + 1] = color.G;
                pixels[idx + 2] = color.B;
                pixels[idx + 3] = 255;
            }
        }
    }
}
