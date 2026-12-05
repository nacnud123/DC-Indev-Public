using System.Numerics;
using ImGuiNET;
using DCI.GameEntity;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks;

using DCI.Core;

namespace DCI.UI;

/// <summary>The hotbar, drawn on ImGui background list so it has no window and takes no input.</summary>
internal class Hotbar : IHotbar
{
    private const int HOTBAR_SLOTS = PlayerInventory.HOTBAR_SLOTS;
    private const int HOTBAR_START = PlayerInventory.HOTBAR_START;
    private static int S => GuiTextures.Scale;
    private static float SLOT_SIZE => 20f * S;
    private static float ITEM_SIZE => 16f * S;
    private static float ITEM_PADDING => (SLOT_SIZE - ITEM_SIZE) / 2f;
    private static float BAR_PADDING => 1f * S;
    private static float HOTBAR_WIDTH => 182f * S;
    private static float HOTBAR_HEIGHT => 22f * S;
    private const int SELECTION_SIZE = 24;
    private static readonly uint ColorWhite = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 1f));
    private static readonly uint ColorShadow = ImGui.ColorConvertFloat4ToU32(new Vector4(0f, 0f, 0f, 0.75f));

    private int mSelectedSlot;

    private const float NAME_SHOW_SECONDS = 2f;
    private const float NAME_FADE_SECONDS = 0.5f;
    private float mNameTimer;
    private string mLastName = "";
    private readonly PlayerInventory mInventory;
    private readonly BlockIconRenderer mIconRenderer;
    private readonly Texture mItemTexture;

    public int SelectedSlotIndex => mSelectedSlot;

    public float GetHotbarX(float displayWidth) => MathF.Floor((displayWidth - HOTBAR_WIDTH) / 2f);
    public float GetHotbarY(float displayHeight) => displayHeight - HOTBAR_HEIGHT - 10f;
    public float HotbarWidth => HOTBAR_WIDTH;

    public Hotbar(BlockIconRenderer iconRenderer, Texture itemTexture, PlayerInventory inventory)
    {
        mIconRenderer = iconRenderer;
        mItemTexture = itemTexture;
        mInventory = inventory;
    }

    /// <summary>Maps onto a contiguous range of the shared PlayerInventory array so this and the inventory screen see the same data</summary>
    private ItemStack? GetSlot(int i) => mInventory.GetSlot(HOTBAR_START + i);
    private void SetSlot(int i, ItemStack? s) => mInventory.SetSlot(HOTBAR_START + i, s);

    public void SetHotbarSlot(int slot) => mSelectedSlot = Math.Clamp(slot, 0, HOTBAR_SLOTS - 1);

    public void ScrollSlot(int direction)
    {
        mSelectedSlot = (mSelectedSlot + direction + HOTBAR_SLOTS) % HOTBAR_SLOTS;
    }

    public void SetBlockInSlot(int slot, BlockType block)
    {
        if (slot >= 0 && slot < HOTBAR_SLOTS)
        {
            SetSlot(slot, ItemStack.FromBlock(block));
        }
    }

    public void SetItemInSlot(int slot, ItemType item)
    {
        if (slot >= 0 && slot < HOTBAR_SLOTS)
        {
            SetSlot(slot, ItemStack.FromItem(item));
        }
    }

    public void SetBlockInCurrentSlot(BlockType block, byte metadata = 0) => SetSlot(mSelectedSlot, ItemStack.FromBlock(block, 1, metadata));
    public void ClearCurrentSlot() => SetSlot(mSelectedSlot, null);

    public BlockType? GetSelectedBlock()
    {
        var stack = GetSlot(mSelectedSlot);
        return stack.HasValue && stack.Value.IsBlock ? stack.Value.Block : null;
    }

    public byte GetSelectedMetadata() => GetSlot(mSelectedSlot)?.Metadata ?? 0;

    public ItemStack? GetSelectedStack() => GetSlot(mSelectedSlot);

    public void Render()
    {
        var displaySize = ImGui.GetIO().DisplaySize;
        var drawList = ImGui.GetBackgroundDrawList();

        // On a whole pixel, so the texture isn't resampled
        float hotbarX = GetHotbarX(displaySize.X);
        float hotbarY = GetHotbarY(displaySize.Y);

        GuiTextures.Draw(drawList, GuiTextures.Gui, 0, 0, 182, 22, hotbarX, hotbarY);
        GuiTextures.Draw(drawList, GuiTextures.Gui, 0, 22, SELECTION_SIZE, SELECTION_SIZE,
            hotbarX + (mSelectedSlot * 20 - 1) * S, hotbarY - S);

        for (int i = 0; i < HOTBAR_SLOTS; i++)
        {
            float slotX = hotbarX + BAR_PADDING + i * SLOT_SIZE;
            float slotY = hotbarY + BAR_PADDING;

            var stack = GetSlot(i);
            if (!stack.HasValue)
                continue;

            DrawItem(drawList, stack.Value, slotX + ITEM_PADDING, slotY + ITEM_PADDING, ITEM_SIZE);

            if (stack.Value.Count > 1)
            {
                var countStr = stack.Value.Count.ToString();
                var textSize = ImGui.CalcTextSize(countStr);
                var countPos = new Vector2(slotX + SLOT_SIZE - textSize.X - 2f, slotY + SLOT_SIZE - textSize.Y - 1f);
                DrawShadowedText(drawList, countPos, countStr);
            }

            UIHelper.DrawDurabilityBar(drawList, stack.Value, slotX, slotY + SLOT_SIZE, SLOT_SIZE);
        }

        var selected = GetSlot(mSelectedSlot);
        string name = selected.HasValue
            ? (selected.Value.IsBlock ? BlockRegistry.GetName(selected.Value.Block, selected.Value.Metadata) : ItemRegistry.GetName(selected.Value.Item))
            : "";

        if (name != mLastName)
        {
            mLastName = name;
            mNameTimer = name.Length > 0 ? NAME_SHOW_SECONDS : 0f;
        }

        mNameTimer = MathF.Max(0f, mNameTimer - ImGui.GetIO().DeltaTime);

        if (mNameTimer > 0f)
        {
            float alpha = MathF.Min(1f, mNameTimer / NAME_FADE_SECONDS);
            var textSize = ImGui.CalcTextSize(name);
            var labelPos = new Vector2((displaySize.X - textSize.X) / 2f, hotbarY - textSize.Y - 52f * UIHelper.UI_SCALE);
            drawList.AddText(labelPos + Vector2.One, ImGui.ColorConvertFloat4ToU32(new Vector4(0f, 0f, 0f, 0.75f * alpha)), name);
            drawList.AddText(labelPos, ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, alpha)), name);
        }
    }

    private void DrawItem(ImDrawListPtr drawList, ItemStack stack, float x, float y, float size)
    {
        var min = new Vector2(x, y);
        var max = new Vector2(x + size, y + size);

        if (stack.IsBlock)
        {
            uint tint = stack.Block == BlockType.Wool
                ? ImGui.ColorConvertFloat4ToU32(new Vector4(WoolColorTable.Get(stack.Metadata), 1f))
                : ColorWhite;
            drawList.AddImage(mIconRenderer.GetIcon(stack.Block, stack.Metadata), min, max, Vector2.Zero, Vector2.One, tint);
        }
        else
        {
            var uv = ItemRegistry.GetItemCoords(stack.Item);
            uint itemTint = ImGui.ColorConvertFloat4ToU32(new Vector4(stack.IconTint, 1f));
            drawList.AddImage(new IntPtr(mItemTexture.Handle), min, max, new Vector2(uv.TopLeft.X, uv.BottomRight.Y),
                new Vector2(uv.BottomRight.X, uv.TopLeft.Y), itemTint);
        }
    }

    private static void DrawShadowedText(ImDrawListPtr drawList, Vector2 pos, string text)
    {
        drawList.AddText(pos + Vector2.One, ColorShadow, text);
        drawList.AddText(pos, ColorWhite, text);
    }
}