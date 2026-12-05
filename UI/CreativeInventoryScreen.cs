using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ImGuiNET;
using DCI.Core;
using DCI.Items;
using DCI.Rendering;

namespace DCI.UI;

/// <summary>Creative item picker: a tabbed grid of blocks and items that go straight into the hotbar.</summary>
public class CreativeInventoryScreen : IGameScreen
{
    private const int BUTTONS_PER_ROW = 9;
    private const float BUTTON_SIZE = 64.0f;
    private readonly Vector2 mWindowPadding = new(50, 80);
    private readonly Vector2 mContentPadding = new(20, 30);

    private const ImGuiWindowFlags K_WINDOW_FLAGS =
        ImGuiWindowFlags.NoTitleBar |
        ImGuiWindowFlags.NoResize |
        ImGuiWindowFlags.NoMove |
        ImGuiWindowFlags.NoCollapse |
        ImGuiWindowFlags.NoBringToFrontOnFocus |
        ImGuiWindowFlags.NoFocusOnAppearing;

    private readonly List<CreativeBlockEntry> mSelectableBlocks;
    private readonly List<(ItemType Type, Item Item)> mSelectableItems;
    private readonly BlockIconRenderer mIconRenderer;
    private readonly Texture mItemTexture;

    private readonly Game mGame;

    private readonly CreativeInventoryTab mInventoryTab;
    private bool mWasOnInventoryTab;

    public CreativeInventoryScreen(Game game, BlockIconRenderer iconRenderer, Texture itemTexture)
    {
        mGame = game;
        mIconRenderer = iconRenderer;
        mItemTexture = itemTexture;

        mSelectableBlocks = CreativeBlockEntries.BuildAll();

        mSelectableItems = ItemRegistry.GetAll().ToList();

        mInventoryTab = new CreativeInventoryTab(game, iconRenderer, itemTexture);
    }

    public void OnClose()
    {
        mInventoryTab.OnClose();
        mWasOnInventoryTab = false;
    }

    public void Render()
    {
        var displaySize = ImGui.GetIO().DisplaySize;

        ImGui.SetNextWindowPos(mWindowPadding);
        ImGui.SetNextWindowSize(displaySize - mWindowPadding * 2);
        ImGui.Begin("Creative Inventory", K_WINDOW_FLAGS);

        if (ImGui.BeginTabBar("##creative_tabs"))
        {
            if (ImGui.BeginTabItem("Blocks"))
            {
                RenderButtonGrid(mSelectableBlocks.Count, i => RenderBlockButton(i, mSelectableBlocks[i]));
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Items"))
            {
                RenderButtonGrid(mSelectableItems.Count, i => RenderItemButton(i, mSelectableItems[i].Type, mSelectableItems[i].Item));
                ImGui.EndTabItem();
            }

            bool onInventoryTab = ImGui.BeginTabItem("Inventory");
            if (onInventoryTab)
            {
                mInventoryTab.Render();
                ImGui.EndTabItem();
            }
            else if (mWasOnInventoryTab)
            {
                mInventoryTab.OnHidden();
            }

            mWasOnInventoryTab = onInventoryTab;

            ImGui.EndTabBar();
        }

        ImGui.End();
    }

    private void RenderButtonGrid(int count, Action<int> renderButton)
    {
        ImGui.Dummy(new Vector2(0, mContentPadding.Y));

        float contentWidth = ImGui.GetContentRegionAvail().X - mContentPadding.X * 2;
        float itemSpacing = ImGui.GetStyle().ItemSpacing.X;
        int numRows = (int)Math.Ceiling((double)count / BUTTONS_PER_ROW);

        for (int row = 0; row < numRows; row++)
        {
            int start = row * BUTTONS_PER_ROW;
            int end = Math.Min(start + BUTTONS_PER_ROW, count);
            int inRow = end - start;

            float rowWidth = inRow * BUTTON_SIZE + (inRow - 1) * itemSpacing;
            float centerOffset = Math.Max(0, (contentWidth - rowWidth) * 0.5f);
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + mContentPadding.X + centerOffset);

            for (int i = start; i < end; i++)
            {
                if (i > start) 
                {
                    ImGui.SameLine();
                }

                renderButton(i);
            }
        }

        ImGui.Dummy(new Vector2(0, mContentPadding.Y));
    }

    private void RenderBlockButton(int index, CreativeBlockEntry entry)
    {
        var player = mGame.GetPlayer;
        var iconPtr = mIconRenderer.GetIcon(entry.Block.Type, entry.Metadata);

        ImGui.PushID($"b_{index}");

        if (player.SelectedBlock == entry.Block.Type && player.SelectedMetadata == entry.Metadata)
        {
            var drawList = ImGui.GetWindowDrawList();
            var pos = ImGui.GetCursorScreenPos() + new Vector2(3, 2);
            uint yellow = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 0f, 1f));
            drawList.AddRect(pos - Vector2.One * 2, pos + new Vector2(BUTTON_SIZE + 4, BUTTON_SIZE + 4), yellow, 0, 0, 3f);
        }

        bool clicked = ImGui.ImageButton($"block_{entry.Block.Type}", iconPtr, new Vector2(BUTTON_SIZE, BUTTON_SIZE), Vector2.Zero, Vector2.One, new Vector4(0, 0, 0, 0), new Vector4(1, 1, 1, 1));

        RenderTooltip(entry.Label);

        if (clicked)
        {
            player.SelectedBlock = entry.Block.Type;
            player.SelectedMetadata = entry.Metadata;
            mGame.Hotbar?.SetBlockInCurrentSlot(entry.Block.Type, entry.Metadata);
            mGame.CloseContainer();
        }

        ImGui.PopID();
    }

    private void RenderItemButton(int index, ItemType type, Item item)
    {
        var uv = item.ItemCoords;
        // Flip V: atlas coordinates start top left, ImGui image UVs bottom left
        var uv0 = new Vector2(uv.TopLeft.X, uv.BottomRight.Y);
        var uv1 = new Vector2(uv.BottomRight.X, uv.TopLeft.Y);

        ImGui.PushID($"i_{index}");

        bool clicked = ImGui.ImageButton($"item_{type}", new IntPtr(mItemTexture.Handle), new Vector2(BUTTON_SIZE, BUTTON_SIZE), uv0, uv1, new Vector4(0, 0, 0, 0), new Vector4(item.IconTint, 1f));

        RenderTooltip(item.Name);

        if (clicked)
        {
            var hotbar = mGame.Hotbar;

            if (hotbar != null)
            {
                hotbar.SetItemInSlot(hotbar.SelectedSlotIndex, type);
            }

            mGame.CloseContainer();
        }

        ImGui.PopID();
    }

    private void RenderTooltip(string name)
    {
        if (!ImGui.IsItemHovered()) 
            return;

        var mousePos = ImGui.GetMousePos();
        var textSize = ImGui.CalcTextSize(name);
        var popupSize = textSize + new Vector2(16, 16);

        ImGui.SetNextWindowPos(mousePos + new Vector2(12, -popupSize.Y / 2f));
        ImGui.SetNextWindowSize(popupSize);
        ImGui.SetNextWindowBgAlpha(0.85f);

        ImGui.Begin("##creative_tooltip",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
            ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoSavedSettings |
            ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoInputs);

        ImGui.SetCursorPos((popupSize - textSize) * 0.5f);
        ImGui.Text(name);

        ImGui.End();
    }
}
