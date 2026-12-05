using System.Numerics;
using ImGuiNET;
using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.UI;

/// <summary>Workbench UI: a 3x3 crafting grid plus the inventory and hotbar, matched by CraftingGrid.</summary>
public class CraftingScreen : InventoryScreenBase, IGameScreen
{
    private const int CRAFT_COLS = 3;
    private const int CRAFT_ROWS = 3;

    private CraftingGrid mCraftGrid = new CraftingGrid(CRAFT_COLS, CRAFT_ROWS);

    protected override WindowKind Kind => WindowKind.Workbench;

    /// <summary>Slot 0 is the result, 1 to 9 the grid (see WindowLayout)</summary>
    protected override ItemStack? LocalContainerSlot(int index) =>
        index == 0 ? mCraftGrid.Result : mCraftGrid.GetSlot(index - 1);

    protected override void SetLocalContainerSlot(int index, ItemStack? stack) => mCraftGrid.SetSlot(index - 1, stack);

    protected override void ClickLocalContainerSlot(int index, bool rightClick)
    {
        if (rightClick)
        {
            HandleCraftRightClick(index - 1);
        }
        else
        {
            HandleCraftLeftClick(index - 1);
        }
    }

    public CraftingScreen(Game game, BlockIconRenderer iconRenderer, Texture itemTexture)
        : base(game, iconRenderer, itemTexture)
    {
    }

    public void OnClose()
    {
        if (CloseScreen())
            return;

        if (mGame.PlayerInventory is { } inv)
        {
            mCraftGrid.ReturnItemsTo(inv);
        }
    }

    public void Render()
    {
        var inv = mGame.PlayerInventory;

        if (inv == null)
            return;

        var io = ImGui.GetIO();
        var drawList = ImGui.GetBackgroundDrawList();

        var o = GuiTextures.Centered(176, 166);
        GuiTextures.Draw(drawList, GuiTextures.Crafting, 0, 0, 176, 166, o.X, o.Y);
        float contentX = Tx(o, 7);
        float craftX = Tx(o, 29), craftY = Ty(o, 16);
        // The big result slot starts at 119, 30; an 18 texel box here centres the item in it
        float resultX = Tx(o, 123), resultY = Ty(o, 34);
        float invY = Ty(o, 83), hotbarY = Ty(o, 141);

        for (int row = 0; row < CRAFT_ROWS; row++)
        {
            for (int col = 0; col < CRAFT_COLS; col++)
            {
                DrawCraftSlot(drawList, row * CRAFT_COLS + col, craftX + col * SLOT_SIZE, craftY + row * SLOT_SIZE);
            }
        }

        DrawResultSlot(drawList, resultX, resultY);

        DrawPlayerInventory(drawList, inv, contentX, invY, hotbarY);

        var mousePos = io.MousePos;

        int hoveredSlot = GetInvSlotAtMouse(mousePos, contentX, invY, hotbarY);
        if (hoveredSlot >= 0)
        {
            var stack = InventorySlot(inv, hoveredSlot);
            if (stack.HasValue)
            {
                DrawTooltip(drawList, mousePos, stack.Value);
            }
        }


        int hoveredCraft = GetCraftSlotAtMouse(mousePos, craftX, craftY);
        if (hoveredCraft >= 0)
        {
            var stack = ContainerSlot(hoveredCraft + 1);
            if (stack.HasValue)
            {
                DrawTooltip(drawList, mousePos, stack.Value);
            }
        }

        ProcessSlotMouse(inv, hoveredCraft >= 0 ? hoveredCraft + 1 : InventoryToComposite(hoveredSlot));

        bool mouseOverResult = mousePos.X >= resultX && mousePos.X < resultX + SLOT_SIZE &&
                               mousePos.Y >= resultY && mousePos.Y < resultY + SLOT_SIZE;

        if (mouseOverResult && ImGui.IsMouseClicked(ImGuiMouseButton.Left) && !SendContainerClick(0, false))
        {
            HandleResultClick();
        }

        DrawCursorStack(drawList, mousePos);
    }

    private void DrawCraftSlot(ImDrawListPtr drawList, int index, float sx, float sy) =>
        DrawSlot(drawList, ContainerSlot(index + 1), sx, sy, composite: index + 1);

    private void DrawResultSlot(ImDrawListPtr drawList, float sx, float sy)
    {
        var result = ContainerSlot(0);
        DrawSlot(drawList, result, sx, sy, isSelected: result.HasValue);
    }

    private int GetCraftSlotAtMouse(Vector2 mousePos, float craftX, float craftY)
    {
        float relX = mousePos.X - craftX;
        float relY = mousePos.Y - craftY;
        if (relX < 0 || relX >= CRAFT_COLS * SLOT_SIZE)
            return -1;

        if (relY < 0 || relY >= CRAFT_ROWS * SLOT_SIZE)
            return -1;

        return (int)(relY / SLOT_SIZE) * CRAFT_COLS + (int)(relX / SLOT_SIZE);
    }

    private void HandleCraftLeftClick(int index)
    {
        var slot = mCraftGrid.GetSlot(index);
        if (!mCursorStack.HasValue)
        {
            if (slot.HasValue)
            {
                mCursorStack = slot;
                mCraftGrid.SetSlot(index, null);
            }

            return;
        }

        var cursor = mCursorStack.Value;
        if (!slot.HasValue)
        {
            mCraftGrid.SetSlot(index, cursor);
            mCursorStack = null;
            return;
        }

        if (slot.Value == cursor)
        {
            int space = GetMaxStackSize(cursor) - slot.Value.Count;
            if (space > 0)
            {
                int transfer = Math.Min(space, cursor.Count);
                mCraftGrid.SetSlot(index, slot.Value.WithCount(slot.Value.Count + transfer));
                int remaining = cursor.Count - transfer;
                mCursorStack = remaining > 0 ? cursor.WithCount(remaining) : null;
                return;
            }
        }

        mCraftGrid.SetSlot(index, cursor);
        mCursorStack = slot;
    }

    private void HandleCraftRightClick(int index)
    {
        var slot = mCraftGrid.GetSlot(index);
        if (!mCursorStack.HasValue)
        {
            if (slot.HasValue)
            {
                int half = (slot.Value.Count + 1) / 2;
                mCursorStack = slot.Value.WithCount(half);
                int remaining = slot.Value.Count - half;
                mCraftGrid.SetSlot(index, remaining > 0 ? slot.Value.WithCount(remaining) : null);
            }

            return;
        }

        var cursor = mCursorStack.Value;
        if (!slot.HasValue)
        {
            mCraftGrid.SetSlot(index, cursor.WithCount(1));
            int remaining = cursor.Count - 1;
            mCursorStack = remaining > 0 ? cursor.WithCount(remaining) : null;
            return;
        }

        if (slot.Value == cursor && slot.Value.Count < GetMaxStackSize(cursor))
        {
            mCraftGrid.SetSlot(index, slot.Value.WithCount(slot.Value.Count + 1));
            int remaining = cursor.Count - 1;
            mCursorStack = remaining > 0 ? cursor.WithCount(remaining) : null;
        }
    }

    private void HandleResultClick()
    {
        if (IsShiftHeld)
        {
            ShiftCraftAll(mCraftGrid);
            return;
        }

        var result = mCraftGrid.TakeResult();

        if (result == null)
            return;

        if (!mCursorStack.HasValue)
        {
            mCursorStack = result;
            return;
        }

        var cursor = mCursorStack.Value;
        if (cursor == result.Value)
        {
            // TakeResult already consumed the ingredients, so overflow must be given/dropped, not discarded
            int space = GetMaxStackSize(cursor) - cursor.Count;
            int merged = Math.Min(space, result.Value.Count);

            if (merged > 0)
                mCursorStack = cursor.WithCount(cursor.Count + merged);

            if (merged < result.Value.Count)
            {
                GiveOrDrop(result.Value.WithCount(result.Value.Count - merged));
            }
        }
        else
        {
            GiveOrDrop(result.Value);
        }
    }
}