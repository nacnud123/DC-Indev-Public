using System.Numerics;
using ImGuiNET;
using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Utils;

namespace DCI.UI;

/// <summary>Survival inventory: armour column, main grid and hotbar, and a 2x2 crafting grid driven by CraftingGrid.</summary>
public class InventoryScreen : InventoryScreenBase, IGameScreen
{
    private const int CRAFT_COLS = 2;
    private const int CRAFT_ROWS = 2;

    private const int ARMOR_COUNT = 4;

    private const int DOLL_SIZE_PX = 96;

    private const int DOLL_BOX_W = 52, DOLL_BOX_H = 70;
    private static float DOLL_DISPLAY_SIZE => DOLL_BOX_W * GuiTextures.Scale;

    private IRenderHandle? mDollTarget;
    private float mDollYaw;

    private static readonly TextureCoords[] ArmorSlotIcons =
    [
        UvHelper.FromTileCoords(10, 0),
        UvHelper.FromTileCoords(10, 1),
        UvHelper.FromTileCoords(10, 2),
        UvHelper.FromTileCoords(10, 3),
    ];

    private CraftingGrid mCraftGrid = new CraftingGrid(CRAFT_COLS, CRAFT_ROWS);

    protected override WindowKind Kind => WindowKind.PlayerInventory;

    /// <summary>Slot 0 is the result, 1 to 4 the crafting grid, 5 to 8 the armour (see WindowLayout)</summary>
    protected override ItemStack? LocalContainerSlot(int index) =>
        index == 0 ? mCraftGrid.Result
        : index < WindowLayout.ARMOR_FIRST ? mCraftGrid.GetSlot(index - 1)
        : mGame.PlayerInventory?.GetArmorSlot((ArmorSlot)(index - WindowLayout.ARMOR_FIRST));

    protected override void SetLocalContainerSlot(int index, ItemStack? stack)
    {
        if (index < WindowLayout.ARMOR_FIRST)
        {
            mCraftGrid.SetSlot(index - 1, stack);
        }
        else
        {
            mGame.PlayerInventory?.SetArmorSlot((ArmorSlot)(index - WindowLayout.ARMOR_FIRST), stack);
        }
    }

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

    public InventoryScreen(Game game, BlockIconRenderer iconRenderer, Texture itemTexture)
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
        GuiTextures.Draw(drawList, GuiTextures.Inventory, 0, 0, 176, 166, o.X, o.Y);
        float armorX = Tx(o, 7), armorColY = Ty(o, 7);
        float slotsX = Tx(o, 7), mainY = Ty(o, 83), hotbarY = Ty(o, 141);
        float craftX = Tx(o, 87), craftY = Ty(o, 25);
        float resultX = Tx(o, 143), resultY = Ty(o, 35);

        for (int i = 0; i < ARMOR_COUNT; i++)
        {
            DrawArmorSlot(drawList, (ArmorSlot)i, armorX, armorColY + i * SLOT_SIZE);
        }

        DrawPlayerInventory(drawList, inv, slotsX, mainY, hotbarY);

        for (int row = 0; row < CRAFT_ROWS; row++)
        {
            for (int col = 0; col < CRAFT_COLS; col++)
            {
                DrawSlot(drawList, ContainerSlot(row * CRAFT_COLS + col + 1), craftX + col * SLOT_SIZE,
                    craftY + row * SLOT_SIZE, composite: row * CRAFT_COLS + col + 1);
            }
        }

        var craftResult = ContainerSlot(0);
        DrawSlot(drawList, craftResult, resultX, resultY, isSelected: craftResult.HasValue);

        // Centred in the box's height
        DrawDoll(drawList, Tx(o, 26), Ty(o, 8 + (DOLL_BOX_H - DOLL_BOX_W) / 2));

        var mousePos = io.MousePos;

        int hoveredArmor = GetArmorSlotAtMouse(mousePos, armorX, armorColY);
        if (hoveredArmor >= 0 && ContainerSlot(WindowLayout.ARMOR_FIRST + hoveredArmor) is { } worn)
        {
            DrawTooltip(drawList, mousePos, worn);
        }

        int hoveredSlot = GetInvSlotAtMouse(mousePos, slotsX, mainY, hotbarY);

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

        int hovered = hoveredArmor >= 0 ? WindowLayout.ARMOR_FIRST + hoveredArmor
            : hoveredCraft >= 0 ? hoveredCraft + 1
            : InventoryToComposite(hoveredSlot);
        ProcessSlotMouse(inv, hovered);

        bool mouseOverResult = mousePos.X >= resultX && mousePos.X < resultX + SLOT_SIZE && mousePos.Y >= resultY &&
                               mousePos.Y < resultY + SLOT_SIZE;

        if (mouseOverResult && ImGui.IsMouseClicked(ImGuiMouseButton.Left) && !SendContainerClick(0, false))
        {
            HandleResultClick();
        }

        DrawCursorStack(drawList, mousePos);
    }

    private void DrawDoll(ImDrawListPtr drawList, float x, float y)
    {
        mDollTarget ??= RenderBackend.Current.CreateRenderTarget(DOLL_SIZE_PX, DOLL_SIZE_PX);
        mDollYaw += 0.01f;

        RenderBackend.Current.BeginRenderTarget(mDollTarget);
        var pose = new PlayerModel.Pose()
        {
            Position = Vector3.Zero,
            BodyYaw = mDollYaw,
            HeadYaw = mDollYaw,
            HeadPitch = 0f,
            WalkPhase = 0f,
            LimbSwing = 0f,
            ArmSwing = 0f,
            IsSneaking = false,
            HeldItem = mGame.Hotbar?.GetSelectedStack(),
            StuckArrows = mGame.GetPlayer?.StuckArrows ?? 0,
            ArrowSeed = mGame.GetPlayer?.Id ?? 0,
        };
        pose.ArmorFrom(mGame.PlayerInventory);
        var view = Matrix4x4.CreateLookAt(new Vector3(0, 1f, 3f), new Vector3(0, 1f, 0), Vector3.UnitY);
        var proj = Matrix4x4.CreatePerspectiveFieldOfView(float.DegreesToRadians(45f), 1f, 0.1f, 10f);
        PlayerModel.DrawPreview(pose, view, proj);
        RenderBackend.Current.EndRenderTarget();

        if (mDollTarget is RenderTargetHandle rt)
        {
            // Framebuffer textures are stored bottom row first and ImGui reads top down, so V is flipped
            drawList.AddImage(new IntPtr(rt.ColorTexture.Handle), new Vector2(x, y),
                new Vector2(x + DOLL_DISPLAY_SIZE, y + DOLL_DISPLAY_SIZE), new Vector2(0f, 1f), new Vector2(1f, 0f));
        }
    }

    private void DrawArmorSlot(ImDrawListPtr drawList, ArmorSlot slot, float sx, float sy)
    {
        int composite = WindowLayout.ARMOR_FIRST + (int)slot;
        var stack = ContainerSlot(composite);
        DrawSlot(drawList, stack, sx, sy, composite: composite);

        if (!stack.HasValue)
        {
            var uv = ArmorSlotIcons[(int)slot];
            var iconMin = new Vector2(sx + ITEM_PADDING, sy + ITEM_PADDING);
            var iconMax = new Vector2(iconMin.X + ITEM_SIZE, iconMin.Y + ITEM_SIZE);
            drawList.AddImage(new IntPtr(mItemTexture.Handle), iconMin, iconMax,
                new Vector2(uv.TopLeft.X, uv.BottomRight.Y), new Vector2(uv.BottomRight.X, uv.TopLeft.Y), ColorBorder);
        }
    }

    private int GetArmorSlotAtMouse(Vector2 mousePos, float armorX, float armorColY)
    {
        float relX = mousePos.X - armorX;
        float relY = mousePos.Y - armorColY;

        if (relX < 0 || relX >= SLOT_SIZE)
            return -1;

        if (relY < 0 || relY >= ARMOR_COUNT * SLOT_SIZE)
            return -1;

        return (int)(relY / SLOT_SIZE);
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

    /// <summary>Taking the crafted result: stack onto the cursor if it matches, otherwise place it on the cursor or into the main inventory</summary>
    private void HandleResultClick()
    {
        if (IsShiftHeld)
        {
            ShiftCraftAll(mCraftGrid);
            return;
        }

        var result = mCraftGrid.TakeResult();

        foreach (var left in mCraftGrid.Leftovers)
        {
            GiveOrDrop(left);
        }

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
            // TakeResult already used the ingredients, so overflow is given or dropped rather than discarded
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
