using DCI.Core;
using ImGuiNET;
using System;
using System.Numerics;
using DCI.Saving;

namespace DCI.UI;

public partial class MainMenuScreen
{
    /// <summary>Draws the saved worlds list with Play, Delete, Rename, New World and Back.</summary>
    private void RenderWorldSelectionScreen(ImGuiWindowFlags flags)
    {
        if (!mAreWorldsLoaded)
        {
            RefreshWorldList();
            mAreWorldsLoaded = true;
        }

        ImGui.Begin("WorldSelectionMenu", flags);

        var windowSize = ImGui.GetWindowSize();
        var cx = windowSize.X * 0.5f;

        DrawTitle("Select World", cx);

        float listW = MathF.Min(600f, windowSize.X - 80f);
        float listH = windowSize.Y - 220f;
        float listX = cx - listW * 0.5f;
        float listY = 90f;

        DrawPanel(listX, listY, listW, listH);

        ImGui.SetCursorPos(new Vector2(listX + 1, listY + 1));
        ImGui.BeginChild("WorldList", new Vector2(listW - 2, listH - 2), ImGuiChildFlags.None);

        if (mAvailableWorlds.Count == 0)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, ColTextMuted);
            var noText = "No worlds found";
            var ntSize = ImGui.CalcTextSize(noText);
            ImGui.SetCursorPos(new Vector2((listW - 2) * 0.5f - ntSize.X * 0.5f, (listH - 2) * 0.5f - ntSize.Y * 0.5f));
            ImGui.Text(noText);
            ImGui.PopStyleColor();
        }

        int doubleClicked = -1;

        if (mAvailableWorlds.Count > 0)
        {
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(0, 0));

            for (int i = 0; i < mAvailableWorlds.Count; i++)
            {
                var world = mAvailableWorlds[i];
                string lastPlayed = world.LastPlayed != DateTime.MinValue ? world.LastPlayed.ToString("yyyy-MM-dd HH:mm") : "Unknown";

                bool selected = mSelectedWorld == i;

                if (i % 2 == 0)
                {
                    var drawList = ImGui.GetWindowDrawList();
                    var cursorScreen = ImGui.GetCursorScreenPos();
                    drawList.AddRectFilled(cursorScreen, new Vector2(cursorScreen.X + listW - 20f, cursorScreen.Y + 48f), ImGui.ColorConvertFloat4ToU32(UITheme.RowStripe));
                }

                if (ImGui.Selectable($"##world_{i}", selected, ImGuiSelectableFlags.AllowDoubleClick, new Vector2(0, 48)))
                {
                    mSelectedWorld = i;
                    if (ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left))
                        doubleClicked = i;
                }

                var itemMin = ImGui.GetItemRectMin();
                var itemMax = ImGui.GetItemRectMax();
                var dl = ImGui.GetWindowDrawList();

                dl.AddText(new Vector2(itemMin.X + 12f, itemMin.Y + 6f), ImGui.ColorConvertFloat4ToU32(ColText), world.WorldName);
                dl.AddText(new Vector2(itemMin.X + 12f, itemMin.Y + 26f), ImGui.ColorConvertFloat4ToU32(ColTextDim), $"Last played: {lastPlayed}");

                string mode = world.IsCreative ? "Creative" : "Survival";
                float modeW = ImGui.CalcTextSize(mode).X;
                dl.AddText(new Vector2(itemMax.X - 12f - modeW, itemMin.Y + 6f),
                    ImGui.ColorConvertFloat4ToU32(world.IsCreative ? ColCreative : ColTextDim), mode);

                if (i < mAvailableWorlds.Count - 1)
                {
                    dl.AddLine(new Vector2(itemMin.X + 8f, itemMax.Y), new Vector2(itemMax.X - 8f, itemMax.Y),
                        ImGui.ColorConvertFloat4ToU32(ColSeparator), 1f);
                }
            }

            ImGui.PopStyleVar();
        }

        ImGui.EndChild();

        // After the list is finished drawing, since loading leaves this screen
        if (doubleClicked >= 0)
        {
            PlayWorld(doubleClicked);
        }

        bool hasSel = mSelectedWorld >= 0 && mSelectedWorld < mAvailableWorlds.Count;

        if (hasSel && ImGui.IsKeyPressed(ImGuiKey.Delete))
            mShowDeleteConfirm = true;

        float btnY = windowSize.Y - 62f;
        float totalW = BUTTON_WIDTH * 5 + BUTTON_SPACING * 4;
        float bx = cx - totalW * 0.5f;

        // Theme 0 is a placeholder; loading reads the real one from the save
        PushDisableableBtn(hasSel, false);
        ImGui.SetCursorPos(new Vector2(bx, btnY));
        if (GuiTextures.Button("Play", new Vector2(BUTTON_WIDTH, BUTTON_HEIGHT), hasSel))
        {
            PlayWorld(mSelectedWorld);
        }
        PopDisableableBtn(hasSel, false);

        PushDisableableBtn(hasSel, true);
        ImGui.SetCursorPos(new Vector2(bx + (BUTTON_WIDTH + BUTTON_SPACING), btnY));
        if (GuiTextures.Button("Delete", new Vector2(BUTTON_WIDTH, BUTTON_HEIGHT), hasSel))
        {
            ClickSound();
            mShowDeleteConfirm = true;
        }
        PopDisableableBtn(hasSel, true);

        PushDisableableBtn(hasSel, false);
        ImGui.SetCursorPos(new Vector2(bx + (BUTTON_WIDTH + BUTTON_SPACING) * 2, btnY));
        if (GuiTextures.Button("Rename", new Vector2(BUTTON_WIDTH, BUTTON_HEIGHT), hasSel))
        {
            ClickSound();
            SetInputBuffer(mRenameBuffer, mAvailableWorlds[mSelectedWorld].WorldName);
            mShowRename = true;
        }
        PopDisableableBtn(hasSel, false);

        PushNormalBtn();
        ImGui.SetCursorPos(new Vector2(bx + (BUTTON_WIDTH + BUTTON_SPACING) * 3, btnY));
        if (GuiTextures.Button("New World", new Vector2(BUTTON_WIDTH, BUTTON_HEIGHT)))
        {
            ClickSound();
            mIsCreative = false;
            mHintTypedName = null;
            mNewWorldDifficulty = Difficulty.Normal;
            SetInputBuffer(mWorldNameBuffer, "New World");
            SetInputBuffer(mSeedBuffer, "");
            mCurrentState = MainMenuState.NewGame;
        }
        PopBtn();

        PushNormalBtn();
        ImGui.SetCursorPos(new Vector2(bx + (BUTTON_WIDTH + BUTTON_SPACING) * 4, btnY));
        if (GuiTextures.Button("Back", new Vector2(BUTTON_WIDTH, BUTTON_HEIGHT)))
        {
            ClickSound();
            mCurrentState = MainMenuState.Title;
        }
        PopBtn();

        // OpenPopup must run before BeginPopupModal shows it; the flag is cleared at once so it fires once
        if (mShowDeleteConfirm && hasSel)
        {
            ImGui.OpenPopup("Delete World?");
            mShowDeleteConfirm = false;
        }

        RenderDeletePopup(cx, windowSize.Y);

        if (mShowRename && hasSel)
        {
            ImGui.OpenPopup("Rename World");
            mShowRename = false;
        }

        RenderRenamePopup(cx, windowSize.Y);

        ImGui.End();
    }

    private void PlayWorld(int index)
    {
        ClickSound();
        var world = mAvailableWorlds[index];
        Serialization.WorldName = world.WorldName;
        OnStartGame?.Invoke(GameSettings.SfxVolume, GameSettings.MusicVolume, world.IsCreative);
    }

    /// <summary>Like the delete popup, called every frame; a name that is empty, invalid or taken leaves the dialog open</summary>
    private void RenderRenamePopup(float cx, float winH)
    {
        bool hasSel = mSelectedWorld >= 0 && mSelectedWorld < mAvailableWorlds.Count;

        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(20, 16));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, ROUNDING);
        ImGui.PushStyleColor(ImGuiCol.PopupBg, ColPanel);
        ImGui.PushStyleColor(ImGuiCol.Border, ColPanelBorder);
        ImGui.PushStyleColor(ImGuiCol.Text, ColText);

        if (ImGui.BeginPopupModal("Rename World", ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoMove))
        {
            var popupW = 360f;
            ImGui.SetWindowSize(new Vector2(popupW, 0));
            ImGui.SetWindowPos(new Vector2(cx - popupW * 0.5f, winH * 0.5f - 70f));

            ImGui.SetNextItemWidth(popupW - 40f);
            ImGui.InputText("##rename", mRenameBuffer, (uint)mRenameBuffer.Length);
            ImGui.Spacing();

            float bw = (popupW - 40f - BUTTON_SPACING) * 0.5f;

            PushNormalBtn();
            if (GuiTextures.Button("Rename", new Vector2(bw, 36), hasSel)
                && Serialization.RenameWorld(mAvailableWorlds[mSelectedWorld].WorldName, GetStringFromBuffer(mRenameBuffer)))
            {
                ClickSound();
                RefreshWorldList();
                ImGui.CloseCurrentPopup();
            }
            PopBtn();

            ImGui.SameLine(0, BUTTON_SPACING);

            PushNormalBtn();
            if (GuiTextures.Button("Cancel", new Vector2(bw, 36)))
            {
                ImGui.CloseCurrentPopup();
            }
            PopBtn();

            ImGui.EndPopup();
        }

        ImGui.PopStyleColor(3);
        ImGui.PopStyleVar(2);
    }

    /// <summary>Must be called every frame (even when not open) since ImGui's popup ID needs BeginPopupModal reached for OpenPopup to work</summary>
    private void RenderDeletePopup(float cx, float winH)
    {
        bool hasSel = mSelectedWorld >= 0 && mSelectedWorld < mAvailableWorlds.Count;

        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(20, 16));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, ROUNDING);
        ImGui.PushStyleColor(ImGuiCol.PopupBg, ColPanel);
        ImGui.PushStyleColor(ImGuiCol.Border, ColPanelBorder);
        ImGui.PushStyleColor(ImGuiCol.Text, ColText);

        if (ImGui.BeginPopupModal("Delete World?", ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoMove))
        {
            var popupW = 360f;
            ImGui.SetWindowSize(new Vector2(popupW, 0));
            ImGui.SetWindowPos(new Vector2(cx - popupW * 0.5f, winH * 0.5f - 70f));

            string name = hasSel ? mAvailableWorlds[mSelectedWorld].WorldName : "";
            ImGui.Text($"Delete \"{name}\"?");
            ImGui.PushStyleColor(ImGuiCol.Text, ColTextDim);
            ImGui.Text("This cannot be undone.");
            ImGui.PopStyleColor();

            ImGui.Spacing();
            ImGui.Spacing();

            float bw = (popupW - 40f - BUTTON_SPACING) * 0.5f;

            bool enter = ImGui.IsKeyPressed(ImGuiKey.Enter, false) || ImGui.IsKeyPressed(ImGuiKey.KeypadEnter, false);

            PushRedBtn();
            if (GuiTextures.Button("Delete", new Vector2(bw, 36)) || (enter && hasSel))
            {
                ClickSound();
                Serialization.DeleteWorld(name);
                mSelectedWorld = -1;
                mAreWorldsLoaded = false;
                RefreshWorldList();
                mAreWorldsLoaded = true;
                ImGui.CloseCurrentPopup();
            }
            PopBtn();

            ImGui.SameLine(0, BUTTON_SPACING);

            PushNormalBtn();
            if (GuiTextures.Button("Cancel", new Vector2(bw, 36)))
            {
                ImGui.CloseCurrentPopup();
            }
            PopBtn();

            ImGui.EndPopup();
        }

        ImGui.PopStyleColor(3);
        ImGui.PopStyleVar(2);
    }
}
