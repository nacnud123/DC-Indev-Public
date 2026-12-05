using System.Numerics;
using ImGuiNET;
using DCI.BlockEntities;
using DCI.Core;
using DCI.Items;
using DCI.Net;
using DCI.Rendering;

namespace DCI.UI;

/// <summary>Chest, double chest and dispenser UI, drawn on their window textures</summary>
public class ContainerScreen : InventoryScreenBase, IGameScreen
{
    private readonly WindowKind mKind;
    private readonly int mColumns;
    private readonly int mRows;

    private ISlotContainer mContainer = null!;

    private float GRID_H => mRows * SLOT_SIZE;

    protected override WindowKind Kind => mKind;

    public ContainerScreen(Game game, BlockIconRenderer iconRenderer, Texture itemTexture, WindowKind kind, int columns)
        : base(game, iconRenderer, itemTexture)
    {
        mKind = kind;
        mColumns = columns;
        mRows = WindowLayout.ContainerSlotCount(kind) / columns;
    }

    public void SetContainer(ISlotContainer container) => mContainer = container;

    public void OnClose()
    {
        CloseScreen();
    }

    protected override ItemStack? LocalContainerSlot(int index) => mContainer.GetSlot(index);

    protected override void SetLocalContainerSlot(int index, ItemStack? stack) => mContainer.SetSlot(index, stack);

    protected override void ClickLocalContainerSlot(int index, bool rightClick) { }

    public void Render()
    {
        var inv = mGame.PlayerInventory;

        if (inv == null || (!IsNetworked && mContainer == null))
            return;

        var io = ImGui.GetIO();
        var drawList = ImGui.GetBackgroundDrawList();
        int s = GuiTextures.Scale;
        Vector2 o;
        float gridX, gridY, invY, hotbarY;

        if (mKind == WindowKind.Dispenser)
        {
            o = GuiTextures.Centered(176, 166);
            GuiTextures.Draw(drawList, GuiTextures.Dispenser, 0, 0, 176, 166, o.X, o.Y);
            (gridX, gridY) = (Tx(o, 61), Ty(o, 16));
            (invY, hotbarY) = (Ty(o, 83), Ty(o, 141));
        }
        else
        {
            // Chest rows, then the texture's last 96 rows (the player inventory) straight underneath
            int top = mRows * 18 + 17;
            o = GuiTextures.Centered(176, top + 96);
            GuiTextures.Draw(drawList, GuiTextures.Container, 0, 0, 176, top, o.X, o.Y);
            GuiTextures.Draw(drawList, GuiTextures.Container, 0, 126, 176, 96, o.X, o.Y + top * s);
            (gridX, gridY) = (Tx(o, 7), Ty(o, 17));
            // The inventory's first box is 13 texels into the bottom part, the hotbar 58 below that
            invY = Ty(o, top + 13);
            hotbarY = invY + 58 * s;
        }

        float contentX = Tx(o, 7);

        for (int row = 0; row < mRows; row++)
        {
            for (int col = 0; col < mColumns; col++)
            {
                int index = row * mColumns + col;
                DrawSlot(drawList, ContainerSlot(index), gridX + col * SLOT_SIZE, gridY + row * SLOT_SIZE, composite: index);
            }
        }

        DrawPlayerInventory(drawList, inv, contentX, invY, hotbarY);

        var mousePos = io.MousePos;
        int hoveredGrid = GetGridSlotAtMouse(mousePos, gridX, gridY);
        int hoveredInv = GetInvSlotAtMouse(mousePos, contentX, invY, hotbarY);

        if (hoveredGrid >= 0 && ContainerSlot(hoveredGrid) is { } gridStack)
        {
            DrawTooltip(drawList, mousePos, gridStack);
        }
        else if (hoveredInv >= 0 && InventorySlot(inv, hoveredInv) is { } invStack)
        {
            DrawTooltip(drawList, mousePos, invStack);
        }

        ProcessSlotMouse(inv, hoveredGrid >= 0 ? hoveredGrid : InventoryToComposite(hoveredInv));

        DrawCursorStack(drawList, mousePos);
    }

    private int GetGridSlotAtMouse(Vector2 mousePos, float gridX, float gridY)
    {
        float relX = mousePos.X - gridX;
        float relY = mousePos.Y - gridY;

        if (relX < 0 || relX >= mColumns * SLOT_SIZE || relY < 0 || relY >= GRID_H)
            return -1;

        return (int)(relY / SLOT_SIZE) * mColumns + (int)(relX / SLOT_SIZE);
    }
}
