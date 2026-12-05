using System.Numerics;
using ImGuiNET;
using DCI.BlockEntities;
using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Rendering;
using DCI.Terrain;

namespace DCI.UI;

/// <summary>Furnace UI: input, fuel and output slots with flame and progress meters; FurnaceData does the smelting.</summary>
public class FurnaceScreen : InventoryScreenBase, IGameScreen
{
    private const int FLAME_W = 14, FLAME_H = 15;
    private const int ARROW_W = 24, ARROW_H = 17;
    /// <summary>The arrow's first row shares the flame's last row, so left of its head the arrow starts a row lower</summary>
    private const int ARROW_HEAD_X = 14;

    private FurnaceData mFurnace = null!;

    protected override WindowKind Kind => WindowKind.Furnace;

    /// <summary>Slot order: input, fuel, output (see WindowLayout)</summary>
    protected override ItemStack? LocalContainerSlot(int index) => index switch
    {
        0 => mFurnace.InputSlot,
        1 => mFurnace.FuelSlot,
        _ => mFurnace.OutputSlot,
    };

    protected override void SetLocalContainerSlot(int index, ItemStack? stack)
    {
        switch (index)
        {
            case 0: mFurnace.InputSlot = stack; break;
            case 1: mFurnace.FuelSlot = stack; break;
            default: mFurnace.OutputSlot = stack; break;
        }
    }

    protected override void ClickLocalContainerSlot(int index, bool rightClick)
    {
        switch (index)
        {
            case 0:
                if (rightClick)
                {
                    HandleFurnaceSlotRight(ref mFurnace.InputSlot);
                }
                else
                {
                    HandleFurnaceSlotLeft(ref mFurnace.InputSlot);
                }
                break;
            case 1:
                if (rightClick)
                {
                    HandleFurnaceSlotRight(ref mFurnace.FuelSlot);
                }
                else
                {
                    HandleFurnaceSlotLeft(ref mFurnace.FuelSlot);
                }
                break;
            default:
                HandleOutputClick();
                break;
        }
    }

    public FurnaceScreen(Game game, BlockIconRenderer iconRenderer, Texture itemTexture)
        : base(game, iconRenderer, itemTexture)
    {
    }

    public void SetFurnace(FurnaceData furnace) => mFurnace = furnace;

    public void OnClose() => CloseScreen();

    public void Render()
    {
        var inv = mGame.PlayerInventory;

        if (inv == null || (!IsNetworked && mFurnace == null))
            return;

        var io = ImGui.GetIO();
        var drawList = ImGui.GetBackgroundDrawList();

        var o = GuiTextures.Centered(176, 166);
        GuiTextures.Draw(drawList, GuiTextures.Furnace, 0, 0, 176, 166, o.X, o.Y);
        float contentX = Tx(o, 7);
        float inputX = Tx(o, 55), inputY = Ty(o, 16);
        float fuelX = Tx(o, 55), fuelY = Ty(o, 52);
        // The big output slot starts at 111, 30; an 18 texel box here centres the item in it
        float outputX = Tx(o, 115), outputY = Ty(o, 34);
        float invY = Ty(o, 83), hotbarY = Ty(o, 141);

        DrawSlot(drawList, ContainerSlot(0), inputX, inputY, composite: 0);
        DrawSlot(drawList, ContainerSlot(1), fuelX, fuelY, composite: 1);
        DrawOutputSlot(drawList, outputX, outputY);
        DrawFlame(drawList, o);
        DrawArrow(drawList, o);

        DrawPlayerInventory(drawList, inv, contentX, invY, hotbarY);

        var mousePos = io.MousePos;

        int hoveredContainer = HitsSlot(mousePos, inputX, inputY) ? 0
            : HitsSlot(mousePos, fuelX, fuelY) ? 1
            : HitsSlot(mousePos, outputX, outputY) ? 2
            : -1;

        if (hoveredContainer >= 0 && ContainerSlot(hoveredContainer) is { } containerStack)
        {
            DrawTooltip(drawList, mousePos, containerStack);
        }

        int hoveredSlot = GetInvSlotAtMouse(mousePos, contentX, invY, hotbarY);
        if (hoveredSlot >= 0)
        {
            var stack = InventorySlot(inv, hoveredSlot);
            if (stack.HasValue)
            {
                DrawTooltip(drawList, mousePos, stack.Value);
            }
        }

        ProcessSlotMouse(inv, hoveredContainer >= 0 ? hoveredContainer : InventoryToComposite(hoveredSlot));

        DrawCursorStack(drawList, mousePos);
    }

    private void DrawOutputSlot(ImDrawListPtr drawList, float sx, float sy) =>
        DrawSlot(drawList, ContainerSlot(2), sx, sy, composite: 2);

    private void DrawFlame(ImDrawListPtr drawList, Vector2 o)
    {
        var windows = mGame.Windows;

        (int remaining, int fuelMax) = IsNetworked
            ? (windows.BurnTime, (int)windows.BurnMax)
            : (mFurnace.BurnTimeRemaining, mFurnace.CurrentFuelMax);

        if (remaining <= 0 || fuelMax <= 0)
            return;

        int h = Math.Min(FLAME_H, (int)MathF.Ceiling((float)FLAME_H * remaining / fuelMax));
        GuiTextures.Draw(drawList, GuiTextures.Furnace, 176, FLAME_H - h, FLAME_W, h, Tx(o, 56), Ty(o, 36 + FLAME_H - h));
    }

    /// <summary>The lit arrow over the empty one, revealed left to right as the item smelts; looks the recipe up every frame, since the input can change</summary>
    private void DrawArrow(ImDrawListPtr drawList, Vector2 o)
    {
        var recipe = SmeltRegistry.FindMatch(ContainerSlot(0));
        int smeltProgress = IsNetworked ? mGame.Windows.CookProgress : mFurnace.SmeltProgress;

        float progress = (recipe != null && recipe.TicksToSmelt > 0)
            ? Math.Clamp((float)smeltProgress / recipe.TicksToSmelt, 0f, 1f)
            : 0f;

        int w = (int)(ARROW_W * progress);
        if (w <= 0)
            return;

        // The shaft skips the sprite's shared first row; the head keeps it
        int shaft = Math.Min(w, ARROW_HEAD_X);
        GuiTextures.Draw(drawList, GuiTextures.Furnace, 176, 15, shaft, ARROW_H - 1, Tx(o, 79), Ty(o, 35));
        if (w > ARROW_HEAD_X)
        {
            GuiTextures.Draw(drawList, GuiTextures.Furnace, 176 + ARROW_HEAD_X, 14, w - ARROW_HEAD_X, ARROW_H,
                Tx(o, 79 + ARROW_HEAD_X), Ty(o, 34));
        }
    }

    private void HandleFurnaceSlotLeft(ref ItemStack? slot)
    {
        if (!mCursorStack.HasValue)
        {
            mCursorStack = slot;
            slot = null;
            return;
        }

        var cursor = mCursorStack.Value;
        if (slot.HasValue && slot.Value == cursor)
        {
            int space = GetMaxStackSize(cursor) - slot.Value.Count;
            if (space > 0)
            {
                int transfer = Math.Min(space, cursor.Count);
                slot = slot.Value.WithCount(slot.Value.Count + transfer);
                int remaining = cursor.Count - transfer;
                mCursorStack = remaining > 0 ? cursor.WithCount(remaining) : null;
                return;
            }
        }

        (slot, mCursorStack) = (mCursorStack, slot);
    }

    private void HandleFurnaceSlotRight(ref ItemStack? slot)
    {
        if (!mCursorStack.HasValue)
        {
            if (!slot.HasValue)
                return;

            int half = (slot.Value.Count + 1) / 2;
            mCursorStack = slot.Value.WithCount(half);
            int remaining = slot.Value.Count - half;
            slot = remaining > 0 ? slot.Value.WithCount(remaining) : null;

            return;
        }

        if (!slot.HasValue)
        {
            slot = mCursorStack.Value.WithCount(1);
            int remaining = mCursorStack.Value.Count - 1;
            mCursorStack = remaining > 0 ? mCursorStack.Value.WithCount(remaining) : null;
        }
    }

    private void HandleOutputClick()
    {
        if (!mFurnace.OutputSlot.HasValue)
            return;

        if (!mCursorStack.HasValue)
        {
            mCursorStack = mFurnace.OutputSlot;
            mFurnace.OutputSlot = null;
            return;
        }

        var cursor = mCursorStack.Value;
        if (cursor == mFurnace.OutputSlot.Value)
        {
            int space = GetMaxStackSize(cursor) - cursor.Count;
            int take = Math.Min(space, mFurnace.OutputSlot.Value.Count);

            if (take > 0)
            {
                mCursorStack = cursor.WithCount(cursor.Count + take);
                int remaining = mFurnace.OutputSlot.Value.Count - take;
                mFurnace.OutputSlot = remaining > 0 ? mFurnace.OutputSlot.Value.WithCount(remaining) : null;
            }
        }
    }

    private bool HitsSlot(Vector2 mouse, float sx, float sy) =>
        mouse.X >= sx && mouse.X < sx + SLOT_SIZE &&
        mouse.Y >= sy && mouse.Y < sy + SLOT_SIZE;
}