using System.Globalization;
using DCI.Rendering;

namespace DCI.Core;

/// <summary>Player options saved as Name=Value lines; Game applies them every frame, so changes take effect live.</summary>
public static class GameSettings
{
    public const int MIN_FOV = 50, MAX_FOV = 110;
    public const float MIN_SENSITIVITY = 0.02f, MAX_SENSITIVITY = 0.3f;
    
    public static readonly string[] RENDER_DISTANCE_NAMES = ["Far", "Normal", "Short", "Tiny"];

    public static int SfxVolume = 85;
    public static int MusicVolume = 25;
    public static float Sensitivity = 0.1f;
    public static int Fov = 70;
    public static int RenderDistance = 128;
    public static bool HasSprintFovKick = true;
    public static PostEffect Effect = PostEffect.None;
    public static bool UseFancyGraphics = true;
    public static bool UseDynamicLighting = true;
    public static bool InvertMouse = false;
    public static bool UseViewBobbing = true;
    public static bool EnableClouds = true;

    public static string TexturePack = "";

    public static int UiScale = 0;

    private const string SAVE_PATH = "settings.cfg";

    public static void Save()
    {
        try
        {
            using var w = new StreamWriter(SAVE_PATH);
            w.WriteLine($"SfxVolume={SfxVolume}");
            w.WriteLine($"MusicVolume={MusicVolume}");
            w.WriteLine($"Sensitivity={Sensitivity.ToString(CultureInfo.InvariantCulture)}");
            w.WriteLine($"Fov={Fov}");
            w.WriteLine($"RenderDistance={RenderDistance}");
            w.WriteLine($"SprintFovKick={HasSprintFovKick}");
            w.WriteLine($"Effect={Effect}");
            w.WriteLine($"UiScale={UiScale}");
            w.WriteLine($"FancyGraphics={UseFancyGraphics}");
            w.WriteLine($"DynamicLighting={UseDynamicLighting}");
            w.WriteLine($"InvertMouse={InvertMouse}");
            w.WriteLine($"ViewBobbing={UseViewBobbing}");
            w.WriteLine($"EnableClouds={EnableClouds}");
            w.WriteLine($"TexturePack={TexturePack}");
        }
        catch (IOException ex)
        {
            Console.WriteLine($"[Settings] Could not save: {ex.Message}");
        }
    }

    public static int StepFor(int blocks) => Math.Clamp((int)MathF.Round(MathF.Log2(256f / Math.Max(blocks, 1))), 0, 3);
    public static int RenderDistanceStep => StepFor(RenderDistance);

    public static void Load()
    {
        if (!File.Exists(SAVE_PATH))
            return;

        foreach (var line in File.ReadAllLines(SAVE_PATH))
        {
            var parts = line.Split('=');
            if (parts.Length != 2)
                continue;

            string v = parts[1].Trim();
            bool isInt = int.TryParse(v, out int i);

            switch (parts[0].Trim())
            {
                case "SfxVolume" when isInt: SfxVolume = Math.Clamp(i, 0, 100); break;
                case "MusicVolume" when isInt: MusicVolume = Math.Clamp(i, 0, 100); break;
                case "Sensitivity" when float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float f):
                    Sensitivity = Math.Clamp(f, MIN_SENSITIVITY, MAX_SENSITIVITY); break;
                case "Fov" when isInt: Fov = Math.Clamp(i, MIN_FOV, MAX_FOV); break;
                case "RenderDistance" when isInt: RenderDistance = 256 >> StepFor(i);  break;
                case "SprintFovKick" when bool.TryParse(v, out bool b): HasSprintFovKick = b; break;
                case "Effect" when Enum.TryParse(v, out PostEffect e): Effect = e; break;
                case "Ascii" when bool.TryParse(v, out bool b): if (b) Effect = PostEffect.Ascii; break;
                case "UiScale" when isInt: UiScale = Math.Clamp(i, 0, 4); break;
                case "FancyGraphics" when bool.TryParse(v, out bool b): UseFancyGraphics = b; break;
                case "DynamicLighting" when bool.TryParse(v, out bool b): UseDynamicLighting = b; break;
                case "InvertMouse" when bool.TryParse(v, out bool b): InvertMouse = b; break;
                case "EnableClouds" when bool.TryParse(v, out bool b): EnableClouds = b; break;
                case "ViewBobbing" when bool.TryParse(v, out bool b): UseViewBobbing = b; break;
                case "TexturePack": TexturePack = v; break;
            }
        }
    }
}
