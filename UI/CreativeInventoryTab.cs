using System.Numerics;
using ImGuiNET;
using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.UI;

public class CreativeInventoryTab : InventoryScreenBase
{
    private const int ARMOR_COUNT = 4;
    private const double CONFIRM_SECONDS = 3.0;

    private static readonly TextureCoords[] ArmorSlotIcons =
    [
        UvHelper.FromTileCoords(10, 0),
        UvHelper.FromTileCoords(10, 1),
        UvHelper.FromTileCoords(10, 2),
        UvHelper.FromTileCoords(10, 3),
    ];

    private static readonly uint ColorSlotBg = ImGui.ColorConvertFloat4ToU32(new Vector4(0.16f, 0.16f, 0.16f, 1f));

    private readonly ItemStack?[] mCraftSlots = new ItemStack?[WindowLayout.ARMOR_FIRST];
    private double mConfirmClearUntil;

    protected override WindowKind Kind => WindowKind.PlayerInventory;

    protected override ItemStack? LocalContainerSlot(int index) =>
        index < WindowLayout.ARMOR_FIRST
            ? mCraftSlots[index]
            : mGame.PlayerInventory?.GetArmorSlot((ArmorSlot)(index - WindowLayout.ARMOR_FIRST));

    protected override void SetLocalContainerSlot(int index, ItemStack? stack)
    {
        if (index < WindowLayout.ARMOR_FIRST)
        {
            mCraftSlots[index] = stack;
        }
        else
        {
            mGame.PlayerInventory?.SetArmorSlot((ArmorSlot)(index - WindowLayout.ARMOR_FIRST), stack);
        }
    }

    protected override void ClickLocalContainerSlot(int index, bool rightClick)
    {
    }

    public CreativeInventoryTab(Game game, BlockIconRenderer iconRenderer, Texture itemTexture)
        : base(game, iconRenderer, itemTexture)
    {
    }

    public void OnClose()
    {
        mConfirmClearUntil = 0;
        if (CloseScreen())
            return;

        ReturnStrays();
    }

    public void OnHidden()
    {
        mConfirmClearUntil = 0;
        if (IsNetworked)
            return;

        ReturnCursorToInventory();
        ReturnStrays();
    }

    private void ReturnStrays()
    {
        for (int i = 0; i < mCraftSlots.Length; i++)
        {
            if (mCraftSlots[i] is { } stack)
            {
                mCraftSlots[i] = null;
                GiveOrDrop(stack);
            }
        }
    }

    public void Render()
    {
        var inv = mGame.PlayerInventory;
        if (inv == null)
            return;

        var drawList = ImGui.GetWindowDrawList();
        var overlay = ImGui.GetForegroundDrawList();
        var mousePos = ImGui.GetIO().MousePos;

        float gap = SLOT_SIZE * 0.5f;
        float gridW = COLS * SLOT_SIZE;
        float totalW = SLOT_SIZE + gap + gridW;

        ImGui.Dummy(new Vector2(0, gap));
        var start = ImGui.GetCursorScreenPos();
        float originX = start.X + MathF.Max(0f, (ImGui.GetContentRegionAvail().X - totalW) * 0.5f);

        float armorX = originX, armorY = start.Y;
        float slotsX = originX + SLOT_SIZE + gap;
        float mainY = start.Y;
        float hotbarY = mainY + MAIN_ROWS * SLOT_SIZE + gap;
        float bottom = MathF.Max(armorY + ARMOR_COUNT * SLOT_SIZE, hotbarY + SLOT_SIZE);

        for (int i = 0; i < ARMOR_COUNT; i++)
        {
            DrawFrame(drawList, armorX, armorY + i * SLOT_SIZE);
        }

        for (int row = 0; row < MAIN_ROWS; row++)
        {
            for (int col = 0; col < COLS; col++)
            {
                DrawFrame(drawList, slotsX + col * SLOT_SIZE, mainY + row * SLOT_SIZE);
            }
        }

        for (int col = 0; col < COLS; col++)
        {
            DrawFrame(drawList, slotsX + col * SLOT_SIZE, hotbarY);
        }

        for (int i = 0; i < ARMOR_COUNT; i++)
        {
            DrawArmorSlot(drawList, (ArmorSlot)i, armorX, armorY + i * SLOT_SIZE);
        }

        DrawPlayerInventory(drawList, inv, slotsX, mainY, hotbarY);

        ImGui.SetCursorScreenPos(start);
        ImGui.Dummy(new Vector2(totalW, bottom - start.Y));

        DrawClearButton(inv, originX, totalW, gap);

        int hoveredArmor = GetArmorSlotAtMouse(mousePos, armorX, armorY);
        int hoveredSlot = GetInvSlotAtMouse(mousePos, slotsX, mainY, hotbarY);

        if (hoveredArmor >= 0 && ContainerSlot(WindowLayout.ARMOR_FIRST + hoveredArmor) is { } worn)
        {
            DrawTooltip(overlay, mousePos, worn);
        }
        else if (hoveredSlot >= 0 && InventorySlot(inv, hoveredSlot) is { } stack)
        {
            DrawTooltip(overlay, mousePos, stack);
        }

        int hovered = hoveredArmor >= 0 ? WindowLayout.ARMOR_FIRST + hoveredArmor : InventoryToComposite(hoveredSlot);
        ProcessSlotMouse(inv, hovered);

        DrawCursorStack(overlay, mousePos);
    }

    private void DrawClearButton(PlayerInventory inv, float originX, float totalW, float gap)
    {
        ImGui.Dummy(new Vector2(0, gap));
        float buttonW = MathF.Min(totalW, 260f * UIHelper.UI_SCALE);
        float buttonH = 36f * UIHelper.UI_SCALE;
        ImGui.SetCursorScreenPos(new Vector2(originX + (totalW - buttonW) * 0.5f, ImGui.GetCursorScreenPos().Y));

        bool confirming = ImGui.GetTime() < mConfirmClearUntil;
        string label = confirming ? "Click again to clear##clear_inv" : "Clear Inventory##clear_inv";

        if (GuiTextures.Button(label, new Vector2(buttonW, buttonH), enabled: !IsNetworked))
        {
            if (confirming)
            {
                ClearAll(inv);
                mConfirmClearUntil = 0;
            }
            else
            {
                mConfirmClearUntil = ImGui.GetTime() + CONFIRM_SECONDS;
            }
        }

        if (IsNetworked && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
        {
            ImGui.SetTooltip("Only in singleplayer: the server doesn't have a way to clear an inventory yet.");
        }

        ImGui.Dummy(new Vector2(0, gap));
    }

    private void ClearAll(PlayerInventory inv)
    {
        for (int i = 0; i < PlayerInventory.TOTAL_SLOTS; i++)
        {
            inv.SetSlot(i, null);
        }

        mCursorStack = null;
        Array.Clear(mCraftSlots);
    }

    private void DrawFrame(ImDrawListPtr drawList, float sx, float sy)
    {
        var min = new Vector2(sx + 1f, sy + 1f);
        var max = new Vector2(sx + SLOT_SIZE - 1f, sy + SLOT_SIZE - 1f);
        drawList.AddRectFilled(min, max, ColorSlotBg);
        drawList.AddRect(min, max, ColorBorder);
    }

    private void DrawArmorSlot(ImDrawListPtr drawList, ArmorSlot slot, float sx, float sy)
    {
        int composite = WindowLayout.ARMOR_FIRST + (int)slot;
        var stack = ContainerSlot(composite);
        DrawSlot(drawList, stack, sx, sy, composite: composite);

        if (stack.HasValue)
            return;

        var uv = ArmorSlotIcons[(int)slot];
        var iconMin = new Vector2(sx + ITEM_PADDING, sy + ITEM_PADDING);
        var iconMax = new Vector2(iconMin.X + ITEM_SIZE, iconMin.Y + ITEM_SIZE);
        drawList.AddImage(new IntPtr(mItemTexture.Handle), iconMin, iconMax,
            new Vector2(uv.TopLeft.X, uv.BottomRight.Y), new Vector2(uv.BottomRight.X, uv.TopLeft.Y), ColorBorder);
    }

    private static int GetArmorSlotAtMouse(Vector2 mousePos, float armorX, float armorY)
    {
        float relX = mousePos.X - armorX;
        float relY = mousePos.Y - armorY;

        if (relX < 0 || relX >= SLOT_SIZE || relY < 0 || relY >= ARMOR_COUNT * SLOT_SIZE)
            return -1;

        return (int)(relY / SLOT_SIZE);
    }
}
