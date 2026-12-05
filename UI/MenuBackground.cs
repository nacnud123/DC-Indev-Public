using ImGuiNET;
using DCI.Rendering;

namespace DCI.UI;

public static class MenuBackground
{
    private const float TILE_PX = 32f;
    private const uint DIRT_TINT = 0xFF404040;
    private const uint GRADIENT_TOP = 0xC0101010, GRADIENT_BOTTOM = 0xD0101010;

    private static Texture? sDirt;

    public static void Draw(bool inWorld)
    {
        var draw = ImGui.GetBackgroundDrawList();
        var size = ImGui.GetIO().DisplaySize;

        if (inWorld)
        {
            draw.AddRectFilledMultiColor(Vector2.Zero, size, GRADIENT_TOP, GRADIENT_TOP, GRADIENT_BOTTOM,
                GRADIENT_BOTTOM);
            return;
        }

        sDirt ??= Texture.LoadFromFile("Resources/GUI/background.png", repeat: true);
        float tile = TILE_PX * UIHelper.UI_SCALE;
        draw.AddImage(new IntPtr(sDirt.Handle), Vector2.Zero, size, Vector2.Zero, size / tile, DIRT_TINT);
    }
}