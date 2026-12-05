using System.Linq;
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

/// <summary>Base for every slot grid inventory screen: layout, slot and cursor drawing, and click handling.</summary>
public abstract class InventoryScreenBase
{
    protected static float SLOT_SIZE => 18f * GuiTextures.Scale;
    protected static float ITEM_SIZE => 16f * GuiTextures.Scale;
    protected static float ITEM_PADDING => (SLOT_SIZE - ITEM_SIZE) / 2f;

    protected static float Tx(Vector2 origin, int texX) => origin.X + texX * GuiTextures.Scale;
    protected static float Ty(Vector2 origin, int texY) => origin.Y + texY * GuiTextures.Scale;
    protected const int COLS = 9;
    protected const int MAIN_ROWS = 3;

    protected static readonly uint ColorBg = ImGui.ColorConvertFloat4ToU32(new Vector4(0.1f, 0.1f, 0.1f, 0.85f));
    protected static readonly uint ColorBorder = ImGui.ColorConvertFloat4ToU32(new Vector4(0.4f, 0.4f, 0.4f, 0.80f));
    protected static readonly uint ColorBorderSel = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 0.90f));
    protected static readonly uint ColorWhite = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 1f));
    protected static readonly uint ColorShadow = ImGui.ColorConvertFloat4ToU32(new Vector4(0f, 0f, 0f, 0.75f));
    private static readonly uint ColorHover = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 0.5f));
    private static readonly uint ColorHoverOutline = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 0.9f));
    private static readonly uint ColorDropTarget = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 0.55f, 1f));
    protected static readonly uint ColorDragHighlight = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 0.30f));
    protected static readonly uint ColorTooltipDim = ImGui.ColorConvertFloat4ToU32(new Vector4(0.7f, 0.7f, 0.7f, 1f));
    protected static readonly uint ColorTooltipBd = ImGui.ColorConvertFloat4ToU32(new Vector4(0.5f, 0.5f, 0.5f, 1f));

    protected readonly Game mGame;
    protected readonly BlockIconRenderer mIconRenderer;
    protected readonly Texture mItemTexture;
    protected ItemStack? mCursorStack;

    protected bool IsNetworked => mGame.IsMultiplayer;

    protected abstract WindowKind Kind { get; }

    protected abstract ItemStack? LocalContainerSlot(int index);

    protected ItemStack? Cursor => IsNetworked ? mGame.Windows.Cursor : mCursorStack;

    protected ItemStack? ContainerSlot(int index) =>
        IsNetworked ? mGame.Windows.SlotAt(index) : LocalContainerSlot(index);

    protected ItemStack? InventorySlot(PlayerInventory inv, int index) =>
        IsNetworked
            ? mGame.Windows.SlotAt(WindowLayout.FromInventoryIndex(Kind, index))
            : inv.GetSlot(index);

    protected abstract void SetLocalContainerSlot(int index, ItemStack? stack);

    protected abstract void ClickLocalContainerSlot(int index, bool rightClick);

    /// <summary>A press with an item on the cursor is held back until release, so dragging across slots can spread the stack</summary>
    private readonly List<int> mDragSlots = new();
    private bool mIsDragging;
    private bool mIsDragRight;

    protected int InventoryToComposite(int inventoryIndex) => WindowLayout.FromInventoryIndex(Kind, inventoryIndex);

    protected void ProcessSlotMouse(PlayerInventory inv, int hovered)
    {
        bool left = ImGui.IsMouseClicked(ImGuiMouseButton.Left);
        bool right = ImGui.IsMouseClicked(ImGuiMouseButton.Right);

        if (!mIsDragging && hovered >= 0 && (left || right))
        {
            if (left && Cursor.HasValue && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left))
            {
                GatherIntoCursor(inv, hovered);
            }
            else if (Cursor.HasValue && !IsShiftHeld && !WindowLayout.IsReadOnly(Kind, hovered))
            {
                mIsDragging = true;
                mIsDragRight = right;
                mDragSlots.Clear();
                mDragSlots.Add(hovered);
            }
            else
            {
                PlainClick(inv, hovered, right);
            }
        }
        else if (mIsDragging)
        {
            if (ImGui.IsMouseDown(mIsDragRight ? ImGuiMouseButton.Right : ImGuiMouseButton.Left))
            {
                if (hovered >= 0 && !mDragSlots.Contains(hovered) && !WindowLayout.IsReadOnly(Kind, hovered))
                {
                    mDragSlots.Add(hovered);
                }
            }
            else
            {
                FinishDrag(inv);
            }
        }

        if (hovered >= 0 && !Cursor.HasValue && !mIsDragging)
        {
            SwapWithHotbarOnNumberKey(inv, hovered);
        }
    }

    private void PlainClick(PlayerInventory inv, int composite, bool right)
    {
        if (WindowLayout.IsReadOnly(Kind, composite) && ContainerSlot(composite) is { } result
            && (IsShiftHeld || Cursor is not { } held || held == result))
        {
            mGame.OnResultTaken(Kind, result);
        }

        if (IsNetworked)
        {
            SendClick(composite, right, IsShiftHeld);
            return;
        }

        // Result and output slots consume ingredients, so the screen handles them
        if (!IsShiftHeld && WindowLayout.IsReadOnly(Kind, composite))
        {
            ClickLocalContainerSlot(composite, right);
            return;
        }

        var click = IsShiftHeld ? ClickType.ShiftLeftClick : right ? ClickType.RightClick : ClickType.LeftClick;
        var slots = BuildLocalComposite(inv);
        var cursor = InventoryClick.Apply(slots, composite, click, mCursorStack, Kind);
        if (!IsShiftHeld)
            mCursorStack = cursor;
        CommitLocalComposite(inv, slots);
    }

    /// <summary>The window as one array, exactly as the server builds it, so the shared click logic runs unchanged offline</summary>
    private ItemStack?[] BuildLocalComposite(PlayerInventory inv)
    {
        int n = WindowLayout.ContainerSlotCount(Kind);
        var slots = new ItemStack?[WindowLayout.TotalSlots(Kind)];

        for (int i = 0; i < n; i++)
        {
            slots[i] = LocalContainerSlot(i);
        }

        for (int i = n; i < slots.Length; i++)
        {
            slots[i] = inv.GetSlot(WindowLayout.ToInventoryIndex(Kind, i));
        }

        return slots;
    }

    private void CommitLocalComposite(PlayerInventory inv, ItemStack?[] slots)
    {
        int n = WindowLayout.ContainerSlotCount(Kind);

        for (int i = 0; i < slots.Length; i++)
        {
            if (WindowLayout.IsReadOnly(Kind, i))
            {
                // Taking from a result/output slot is the one write allowed there; a furnace output really does shrink
                if (Kind == WindowKind.Furnace && !Same(LocalContainerSlot(i), slots[i]))
                {
                    SetLocalContainerSlot(i, slots[i]);
                }

                continue;
            }

            if (i < n)
            {
                if (!Same(LocalContainerSlot(i), slots[i]))
                {
                    SetLocalContainerSlot(i, slots[i]);
                }
            }
            else
            {
                int invIndex = WindowLayout.ToInventoryIndex(Kind, i);

                if (!Same(inv.GetSlot(invIndex), slots[i]))
                {
                    inv.SetSlot(invIndex, slots[i]);
                }
            }
        }
    }

    private static bool Same(ItemStack? a, ItemStack? b) =>
        a.HasValue == b.HasValue && (!a.HasValue || (a.Value == b!.Value && a.Value.Count == b.Value.Count));

    private void FinishDrag(PlayerInventory inv)
    {
        mIsDragging = false;

        if (Cursor is not { } cursor)
            return;

        if (mDragSlots.Count == 1)
        {
            PlainClick(inv, mDragSlots[0], mIsDragRight);
            return;
        }

        if (IsNetworked)
        {
            mGame.Windows.SendDrag(mDragSlots, mIsDragRight, mGame.Network!);
            return;
        }

        var slots = BuildLocalComposite(inv);
        mCursorStack = InventoryClick.Drag(slots, mDragSlots, mIsDragRight, cursor, Kind);
        CommitLocalComposite(inv, slots);
    }

    private void GatherIntoCursor(PlayerInventory inv, int hovered)
    {
        if (IsNetworked)
        {
            mGame.Windows.SendGather(hovered, mGame.Network!);
            return;
        }

        var slots = BuildLocalComposite(inv);
        mCursorStack = InventoryClick.Gather(slots, mCursorStack, Kind);
        CommitLocalComposite(inv, slots);
    }

    private void SwapWithHotbarOnNumberKey(PlayerInventory inv, int hovered)
    {
        for (int k = 0; k < PlayerInventory.HOTBAR_SLOTS; k++)
        {
            if (!ImGui.IsKeyPressed(ImGuiKey._1 + k, false))
                continue;

            if (IsNetworked)
            {
                mGame.Windows.SendHotbarSwap(hovered, k, mGame.Network!);
                return;
            }

            var slots = BuildLocalComposite(inv);
            InventoryClick.SwapWithHotbar(slots, hovered, k, Kind);
            CommitLocalComposite(inv, slots);
            return;
        }
    }

    protected bool SendContainerClick(int index, bool rightClick) =>
        SendClick(index, rightClick, IsShiftHeld);

    protected bool CloseScreen()
    {
        if (!IsNetworked)
        {
            ReturnCursorToInventory();
            return false;
        }

        mGame.CloseServerWindow();
        return true;
    }

    private bool SendClick(int composite, bool rightClick, bool shift)
    {
        if (!IsNetworked)
            return false;

        var click = (rightClick, shift) switch
        {
            (_, true) => ClickType.ShiftLeftClick,
            (true, false) => ClickType.RightClick,
            (false, false) => ClickType.LeftClick,
        };

        mGame.Windows.SendClick(composite, click, mGame.Network!);
        return true;
    }

    /// <summary>Asked of the keyboard directly as well: ImGui derives KeyShift from its own key events, which lag a frame behind</summary>
    protected bool IsShiftHeld => ImGui.GetIO().KeyShift
        || mGame.IsKeyDown(Silk.NET.Input.Key.ShiftLeft) || mGame.IsKeyDown(Silk.NET.Input.Key.ShiftRight);

    protected InventoryScreenBase(Game game, BlockIconRenderer iconRenderer, Texture itemTexture)
    {
        mGame = game;
        mIconRenderer = iconRenderer;
        mItemTexture = itemTexture;
    }

    protected void ReturnCursorToInventory()
    {
        mIsDragging = false;

        if (!mCursorStack.HasValue)
            return;

        GiveOrDrop(mCursorStack.Value);
        mCursorStack = null;
    }

    protected void ShiftCraftAll(CraftingGrid grid)
    {
        var inventory = mGame.PlayerInventory;

        // 64 * 9 slots is more than any grid can yield; the cap only guards against a runaway loop
        for (int i = 0; i < 576 && inventory != null && grid.Result.HasValue; i++)
        {
            var crafted = grid.TakeResult();

            foreach (var left in grid.Leftovers)
            {
                GiveOrDrop(left);
            }

            if (crafted == null)
                return;

            if (inventory.AddGetRemainder(crafted.Value) is { } leftover)
            {
                GiveOrDrop(leftover); // inventory full: the ingredients are already spent, so don't lose the output
                return;
            }
        }
    }

    protected void GiveOrDrop(ItemStack stack)
    {
        // Not `?.AddGetRemainder(stack) ?? stack`: null means the whole stack fit
        var inventory = mGame.PlayerInventory;
        ItemStack? leftover = inventory == null ? stack : inventory.AddGetRemainder(stack);

        if (leftover is not { } rest)
            return;

        var world = GameContext.Current.GetWorld;
        var player = GameContext.Current.GetPlayer;

        if (world == null || player == null)
            return;

        world.AddEntity(new DroppedItemEntity(player.Position + new Vector3(0f, 0.5f, 0f), rest) { PickupDelay = DroppedItemEntity.THROWN_PICKUP_DELAY });
    }

    protected void DrawPlayerInventory(ImDrawListPtr drawList, PlayerInventory inv, float contentX, float invY,
        float hotbarY)
    {
        for (int row = 0; row < MAIN_ROWS; row++)
        {
            for (int col = 0; col < COLS; col++)
            {
                DrawInvSlot(drawList, inv, row * COLS + col, contentX + col * SLOT_SIZE, invY + row * SLOT_SIZE, false);
            }
        }

        int selectedHotbar = mGame.Hotbar?.SelectedSlotIndex ?? -1;
        for (int col = 0; col < COLS; col++)
        {
            DrawInvSlot(drawList, inv, PlayerInventory.HOTBAR_START + col, contentX + col * SLOT_SIZE, hotbarY, col == selectedHotbar);
        }
    }

    protected void DrawCursorStack(ImDrawListPtr drawList, Vector2 mousePos)
    {
        if (Cursor is not { } cursor)
            return;

        float cx = mousePos.X - ITEM_SIZE / 2f;
        float cy = mousePos.Y - ITEM_SIZE / 2f;

        DrawItem(drawList, cursor, cx, cy, ITEM_SIZE);

        if (cursor.Count > 1)
        {
            var countStr = cursor.Count.ToString();
            var textSize = ImGui.CalcTextSize(countStr);
            DrawShadowedText(drawList, new Vector2(cx + ITEM_SIZE - textSize.X - 2f, cy + ITEM_SIZE - textSize.Y - 1f), countStr);
        }
    }

    protected void DrawInvSlot(ImDrawListPtr drawList, PlayerInventory inv, int slotIndex, float sx, float sy, bool isSelected)
    {
        DrawSlotContents(drawList, InventorySlot(inv, slotIndex), sx, sy, isSelected, InventoryToComposite(slotIndex));
    }

    protected void DrawSlot(ImDrawListPtr drawList, ItemStack? stack, float sx, float sy, bool isSelected = false, int composite = -1)
    {
        DrawSlotContents(drawList, stack, sx, sy, isSelected, composite);
    }

    private bool IsDropTarget(int composite) => composite >= 0 && !WindowLayout.IsReadOnly(Kind, composite);

    private void DrawSlotContents(ImDrawListPtr drawList, ItemStack? stack, float sx, float sy, bool isSelected, int composite)
    {
        var min = new Vector2(sx + ITEM_PADDING, sy + ITEM_PADDING);
        var max = min + new Vector2(ITEM_SIZE, ITEM_SIZE);

        if (isSelected)
        {
            drawList.AddRect(min, max, ColorBorderSel, 0f, ImDrawFlags.None, 2f);
        }
        if (mIsDragging && mDragSlots.Contains(composite))
        {
            drawList.AddRectFilled(min, max, ColorDragHighlight);
        }

        if (stack.HasValue)
        {
            DrawItem(drawList, stack.Value, min.X, min.Y, ITEM_SIZE);
        }

        // The whole cell, tested the way the click hit tests are; not IsMouseHoveringRect, which clips to the
        // current ImGui window, and these screens draw on the background list with no window of their own
        var cellMin = new Vector2(sx, sy);
        var cellMax = new Vector2(sx + SLOT_SIZE, sy + SLOT_SIZE);
        var mouse = ImGui.GetIO().MousePos;
        if (mouse.X >= cellMin.X && mouse.X < cellMax.X && mouse.Y >= cellMin.Y && mouse.Y < cellMax.Y)
        {
            drawList.AddRectFilled(min, max, ColorHover);
            drawList.AddRect(min, max, ColorHoverOutline, 0f, ImDrawFlags.None, MathF.Max(1f, GuiTextures.Scale * 0.5f));

            // Carrying something: the carried item covers the item area, so the target is marked round the cell
            if (Cursor.HasValue && IsDropTarget(composite))
            {
                drawList.AddRect(cellMin, cellMax, ColorDropTarget, 0f, ImDrawFlags.None, MathF.Max(2f, GuiTextures.Scale));
            }
        }

        // Count and durability over the hover, so they stay readable
        if (!stack.HasValue)
            return;

        DrawCount(drawList, stack.Value.Count, sx, sy);
        UIHelper.DrawDurabilityBar(drawList, stack.Value, sx, sy + SLOT_SIZE, SLOT_SIZE);
    }

    protected void DrawCount(ImDrawListPtr drawList, int count, float sx, float sy)
    {
        if (count <= 1)
            return;

        var countStr = count.ToString();
        var textSize = ImGui.CalcTextSize(countStr);
        DrawShadowedText(drawList, new Vector2(sx + SLOT_SIZE - textSize.X - 2f, sy + SLOT_SIZE - textSize.Y - 1f),
            countStr);
    }

    protected void DrawItem(ImDrawListPtr drawList, ItemStack stack, float x, float y, float size) =>
        ItemIcons.DrawItem(drawList, mIconRenderer, mItemTexture, stack, x, y, size);

    protected int GetInvSlotAtMouse(Vector2 mousePos, float slotsX, float mainY, float hotbarY)
    {
        float relX = mousePos.X - slotsX;
        if (relX < 0 || relX >= COLS * SLOT_SIZE)
            return -1;

        int col = (int)(relX / SLOT_SIZE);

        float relMainY = mousePos.Y - mainY;

        if (relMainY >= 0 && relMainY < MAIN_ROWS * SLOT_SIZE)
            return (int)(relMainY / SLOT_SIZE) * COLS + col;

        float relHotY = mousePos.Y - hotbarY;

        if (relHotY >= 0 && relHotY < SLOT_SIZE)
            return PlayerInventory.HOTBAR_START + col;

        return -1;
    }

    protected string GetName(ItemStack stack) => stack.IsBlock ? BlockRegistry.GetName(stack.Block, stack.Metadata) : ItemRegistry.GetName(stack.Item);

    protected int GetMaxStackSize(ItemStack stack) => stack.IsBlock ? BlockRegistry.Get(stack.Block).MaxStackSize : ItemRegistry.Get(stack.Item).MaxStackSize;

    protected void DrawShadowedText(ImDrawListPtr drawList, Vector2 pos, string text)
    {
        drawList.AddText(pos + Vector2.One, ColorShadow, text);
        drawList.AddText(pos, ColorWhite, text);
    }

    protected void DrawTooltip(ImDrawListPtr drawList, Vector2 mousePos, ItemStack stack) =>
        DrawTooltip(drawList, mousePos, GetName(stack), DescribeStack(stack));

    private string DescribeStack(ItemStack stack)
    {
        if (stack.IsBlock)
            return "";

        var def = ItemRegistry.Get(stack.Item);
        var lines = new List<string>();

        if (def.IsTool)
        {
            lines.Add($"{def.ToolTier} {def.ToolType}  -  Damage {def.AttackDamage}");
        }

        if (def.IsArmor)
        {
            lines.Add($"{def.ArmorSlot}  -  Armor +{def.ArmorPoints}");
        }

        if (def.IsFood)
        {
            lines.Add($"Restores {def.FoodRestore} health");
        }

        if (def.MaxDurability > 0)
        {
            lines.Add($"Durability {stack.Durability}/{def.MaxDurability}");
        }

        return string.Join("\n", lines);
    }

    protected void DrawTooltip(ImDrawListPtr drawList, Vector2 mousePos, string text, string extra = "")
    {
        var nameSize = ImGui.CalcTextSize(text);
        var extraSize = extra.Length > 0 ? ImGui.CalcTextSize(extra) : Vector2.Zero;
        var textSize = new Vector2(MathF.Max(nameSize.X, extraSize.X), nameSize.Y + extraSize.Y);
        var padding = new Vector2(8f, 6f);
        var bgMin = mousePos + new Vector2(14f, -textSize.Y / 2f - padding.Y);
        var bgMax = bgMin + textSize + padding * 2;
        drawList.AddRectFilled(bgMin, bgMax, ColorBg, 3f);
        drawList.AddRect(bgMin, bgMax, ColorTooltipBd, 3f);
        drawList.AddText(bgMin + padding, ColorWhite, text);

        if (extra.Length > 0)
        {
            drawList.AddText(bgMin + padding + new Vector2(0f, nameSize.Y), ColorTooltipDim, extra);
        }
    }
}
