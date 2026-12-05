using Silk.NET.OpenGL;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace DCI.Rendering;

/// <summary>F2 and F7 images: read back from GL and saved to a screenshots folder beside the game, named by date and time</summary>
public static class Screenshots
{
    private const string FOLDER = "screenshots";

    public static string NextPath(string prefix)
    {
        Directory.CreateDirectory(FOLDER);
        string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH.mm.ss");
        string path = Path.Combine(FOLDER, $"{prefix}_{stamp}.png");
        for (int n = 2; File.Exists(path); n++)
        {
            path = Path.Combine(FOLDER, $"{prefix}_{stamp}_{n}.png");
        }

        return Path.GetFullPath(path);
    }

    /// <summary>The bound framebuffer's colour as an image, flipped since GL rows start at the bottom</summary>
    public static unsafe Image<Rgb24> ReadFramebuffer(int width, int height)
    {
        var gl = GlContext.Gl;
        var pixels = new byte[width * height * 3];
        gl.PixelStore(PixelStoreParameter.PackAlignment, 1);
        fixed (byte* p = pixels)
        {
            gl.ReadPixels(0, 0, (uint)width, (uint)height, PixelFormat.Rgb, PixelType.UnsignedByte, p);
        }

        var image = Image.LoadPixelData<Rgb24>(pixels, width, height);
        image.Mutate(x => x.Flip(FlipMode.Vertical));
        return image;
    }

    /// <summary>Encodes on a worker thread, since a large map takes seconds; disposes the image when done</summary>
    public static void SaveAsync(Image<Rgb24> image, string path)
    {
        Task.Run(() =>
        {
            try
            {
                image.SaveAsPng(path);
                Console.WriteLine($"[Screenshot] Saved {path}");
            }
            catch (Exception e)
            {
                Console.WriteLine($"[Screenshot] Could not save {path}: {e.Message}");
            }
            finally
            {
                image.Dispose();
            }
        });
    }
}
