using System.Numerics;
using ImGuiNET;
using DCI.Items;

namespace DCI.UI;

/// <summary>Shared, stateless drawing helpers used by multiple inventory/hotbar screens.</summary>
internal static class UIHelper
{
    public static float UI_SCALE { get; set; } = 1f;

    private const float BASELINE_HEIGHT = 1080f;

    public static void InitScale(int windowHeight)
    {
        UI_SCALE = Math.Clamp(windowHeight / BASELINE_HEIGHT, 1f, 3f);
    }

    private static readonly uint ColorDurBg = ImGui.ColorConvertFloat4ToU32(new Vector4(0f, 0f, 0f, 0.80f));

    internal static void DrawDurabilityBar(ImDrawListPtr drawList, ItemStack stack, float sx, float sy, float slotWidth)
    {
        if (!stack.HasDurability)
            return;

        var def = ItemRegistry.Get(stack.Item);

        if (def.MaxDurability <= 0)
            return;

        if (stack.Durability == def.MaxDurability)
            return;

        float frac = (float)stack.Durability / def.MaxDurability;

        // Ramps each channel independently, clamping at 1 past the 0.5 midpoint so it never dips to brown.
        float r = Math.Clamp(2f * (1f - frac), 0f, 1f);
        float g = Math.Clamp(2f * frac, 0f, 1f);
        var barColor = ImGui.ColorConvertFloat4ToU32(new Vector4(r, g, 0f, 1f));

        float barY = sy - 3f;
        drawList.AddRectFilled(new Vector2(sx + 2f, barY), new Vector2(sx + slotWidth - 2f, barY + 2f), ColorDurBg);
        drawList.AddRectFilled(new Vector2(sx + 2f, barY), new Vector2(sx + 2f + (slotWidth - 4f) * frac, barY + 2f),
            barColor);
    }
}