using System.Numerics;
using ImGuiNET;

namespace DCI.UI;

/// <summary>The GUI textures, and drawing a rectangle of one at the GUI's pixel scale</summary>
internal static class GuiTextures
{
    public static Texture Inventory = null!, Crafting = null!, Furnace = null!, Dispenser = null!, Container = null!,
        Gui = null!, Icons = null!;

    public static int Scale => Math.Max(1, (int)MathF.Round(UIHelper.UI_SCALE * 2.5f, MidpointRounding.AwayFromZero));

    public static void Load()
    {
        Inventory = Texture.LoadFromFile("Resources/GUI/inventory.png");
        Crafting = Texture.LoadFromFile("Resources/GUI/crafting.png");
        Furnace = Texture.LoadFromFile("Resources/GUI/furnace.png");
        Dispenser = Texture.LoadFromFile("Resources/GUI/dispenser.png");
        Container = Texture.LoadFromFile("Resources/GUI/container.png");
        Gui = Texture.LoadFromFile("Resources/GUI/gui.png");
        Icons = Texture.LoadFromFile("Resources/GUI/gui_icons.png");
    }

    public static void Dispose()
    {
        foreach (var t in new[] { Inventory, Crafting, Furnace, Dispenser, Container, Gui, Icons })
        {
            t?.Dispose();
        }
    }

    public static void Draw(ImDrawListPtr drawList, Texture tex, int sx, int sy, int w, int h, float x, float y) =>
        Draw(drawList, tex, sx, sy, w, h, x, y, Scale);

    public static void Draw(ImDrawListPtr drawList, Texture tex, int sx, int sy, int w, int h, float x, float y, int s)
    {
        float u0 = sx / (float)tex.Width, u1 = (sx + w) / (float)tex.Width;
        // Loaded bottom row first, so the image's top row is v = 1
        float vTop = 1f - sy / (float)tex.Height, vBottom = 1f - (sy + h) / (float)tex.Height;
        drawList.AddImage(new IntPtr(tex.Handle), new Vector2(x, y), new Vector2(x + w * s, y + h * s), new Vector2(u0, vTop), new Vector2(u1, vBottom));
    }

    private const int BUTTON_W = 200, BUTTON_H = 20;
    private const int BUTTON_DISABLED_Y = 46, BUTTON_NORMAL_Y = 66, BUTTON_HOVER_Y = 86;
    private const int BUTTON_END = 4;

    private static readonly uint ButtonText = ImGui.ColorConvertFloat4ToU32(new Vector4(0.88f, 0.88f, 0.88f, 1f));
    private static readonly uint ButtonTextHover = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 0.63f, 1f));
    private static readonly uint ButtonTextDisabled = ImGui.ColorConvertFloat4ToU32(new Vector4(0.63f, 0.63f, 0.63f, 1f));
    private static readonly uint ButtonTextShadow = ImGui.ColorConvertFloat4ToU32(new Vector4(0.15f, 0.15f, 0.15f, 1f));

    /// <summary>Drop in for ImGui.Button, drawn from gui.png; a zero size fits the label like ImGui does, and a disabled button never reports a click</summary>
    public static bool Button(string label, Vector2 size = default, bool enabled = true)
    {
        string text = label.Split("##")[0];
        var textSize = ImGui.CalcTextSize(text);
        var style = ImGui.GetStyle();
        if (size.X <= 0f)
            size.X = textSize.X + style.FramePadding.X * 4f;
        if (size.Y <= 0f)
            size.Y = ImGui.GetFrameHeight();

        var pos = ImGui.GetCursorScreenPos();
        bool pressed = ImGui.InvisibleButton(label, size) && enabled;
        bool hovered = enabled && ImGui.IsItemHovered();
        int row = !enabled ? BUTTON_DISABLED_Y : hovered ? BUTTON_HOVER_Y : BUTTON_NORMAL_Y;

        // The biggest whole texel size that fits the height, so the pixel art stays crisp; centred in the space given
        int k = Math.Max(1, (int)(size.Y / BUTTON_H));
        int texelsW = Math.Max(BUTTON_END * 2, (int)(size.X / k));
        float x = MathF.Floor(pos.X + (size.X - texelsW * k) / 2f);
        float y = MathF.Floor(pos.Y + (size.Y - BUTTON_H * k) / 2f);

        var drawList = ImGui.GetWindowDrawList();
        DrawButtonStrip(drawList, row, texelsW, k, x, y);

        // Shadowed like the inventory counts, a texel down and right
        var textPos = new Vector2(MathF.Floor(pos.X + (size.X - textSize.X) / 2f), MathF.Floor(pos.Y + (size.Y - textSize.Y) / 2f));
        drawList.AddText(textPos + new Vector2(k, k) * 0.5f, ButtonTextShadow, text);
        drawList.AddText(textPos, !enabled ? ButtonTextDisabled : hovered ? ButtonTextHover : ButtonText, text);
        return pressed;
    }

    /// <summary>Narrower than the texture: its left and right halves, so both rounded ends survive. Wider: both ends with the middle repeated between</summary>
    private static void DrawButtonStrip(ImDrawListPtr drawList, int row, int texelsW, int k, float x, float y)
    {
        if (texelsW <= BUTTON_W)
        {
            int left = texelsW / 2, right = texelsW - left;
            Draw(drawList, Gui, 0, row, left, BUTTON_H, x, y, k);
            Draw(drawList, Gui, BUTTON_W - right, row, right, BUTTON_H, x + left * k, y, k);
            return;
        }

        int half = BUTTON_W / 2;
        Draw(drawList, Gui, 0, row, half, BUTTON_H, x, y, k);
        int middle = BUTTON_W - BUTTON_END * 2;
        for (int done = half; done < texelsW - half;)
        {
            int piece = Math.Min(middle, texelsW - half - done);
            Draw(drawList, Gui, BUTTON_END, row, piece, BUTTON_H, x + done * k, y, k);
            done += piece;
        }
        Draw(drawList, Gui, half, row, half, BUTTON_H, x + (texelsW - half) * k, y, k);
    }

    public static Vector2 Centered(int w, int h)
    {
        var d = ImGui.GetIO().DisplaySize;
        int s = Scale;
        return new Vector2(MathF.Floor((d.X - w * s) / 2f), MathF.Floor((d.Y - h * s) / 2f));
    }
}