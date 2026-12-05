using ImGuiNET;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.UI;

internal static class ItemIcons
{
    internal static void DrawItem(ImDrawListPtr drawList, BlockIconRenderer icons, Texture itemTexture, ItemStack stack,
        float x, float y, float size, float alpha = 1f)
    {
        var min = new Vector2(x, y);
        var max = new Vector2(x + size, y + size);
        if (stack.IsBlock)
        {
            var rgb = stack.Block == BlockType.Wool ? WoolColorTable.Get(stack.Metadata) : Vector3.One;
            drawList.AddImage(icons.GetIcon(stack.Block, stack.Metadata), min, max, Vector2.Zero, Vector2.One,
                ImGui.ColorConvertFloat4ToU32(new Vector4(rgb, alpha)));
            return;
        }

        var uv = ItemRegistry.GetItemCoords(stack.Item);
        drawList.AddImage(new IntPtr(itemTexture.Handle), min, max, new Vector2(uv.TopLeft.X, uv.BottomRight.Y),
            new Vector2(uv.BottomRight.X, uv.TopLeft.Y), ImGui.ColorConvertFloat4ToU32(new Vector4(stack.IconTint, alpha)));
    }
}