using DCI.Core;
using ImGuiNET;
using System;
using System.Numerics;
using DCI.Saving;

namespace DCI.UI;

public partial class MainMenuScreen
{
    private string? mHintTypedName;
    private string mHintSavedName = "";

    /// <summary>Renders the "Create New World" form and hands off to Game.cs via <see cref="OnStartGame"/> on Create.</summary>
    private void RenderNewGameScreen(ImGuiWindowFlags flags)
    {
        ImGui.Begin("NewGameMenu", flags);

        var windowSize = ImGui.GetWindowSize();
        var cx = windowSize.X * 0.5f;
        var cy = windowSize.Y * 0.5f;

        DrawTitle("Create New World", cx);

        const float labelH = 22f;
        const float inputH = 22f;
        const float rowGap = 10f;
        const float bigGap = 50f;

        float formW = 440f;
        float formH = PANEL_PAD
                      + labelH + inputH + rowGap
                      + labelH + inputH + rowGap
                      + BUTTON_HEIGHT + rowGap
                      + BUTTON_HEIGHT + bigGap
                      + BUTTON_HEIGHT + rowGap
                      + BUTTON_HEIGHT
                      + PANEL_PAD;

        float formX = cx - formW * 0.5f;
        float formY = cy - formH * 0.5f - 20f;

        DrawPanel(formX, formY, formW, formH);

        float fieldW = formW - PANEL_PAD * 2;
        float fieldX = formX + PANEL_PAD;
        float y = formY + PANEL_PAD;

        ImGui.PushStyleColor(ImGuiCol.Text, ColText);
        ImGui.SetCursorPos(new Vector2(fieldX, y));
        ImGui.Text("World Name");
        ImGui.PopStyleColor();

        // Warns before Create when the name is taken (or altered), showing the name it will really get
        string typedName = GetStringFromBuffer(mWorldNameBuffer).Trim();
        if (typedName != mHintTypedName)
        {
            mHintTypedName = typedName;
            mHintSavedName = Serialization.UniqueWorldName(typedName);
        }
        string savedName = mHintSavedName;
        if (typedName.Length > 0 && savedName != typedName)
        {
            string hint = $"Will be saved as: {savedName}";
            float hintW = ImGui.CalcTextSize(hint).X;
            ImGui.SetCursorPos(new Vector2(fieldX + fieldW - hintW, y));
            ImGui.PushStyleColor(ImGuiCol.Text, ColTextDim);
            ImGui.Text(hint);
            ImGui.PopStyleColor();
        }
        y += labelH;
        ImGui.SetCursorPos(new Vector2(fieldX, y));
        ImGui.SetNextItemWidth(fieldW);
        ImGui.InputText("##worldname", mWorldNameBuffer, (uint)mWorldNameBuffer.Length);
        y += inputH + rowGap;

        ImGui.PushStyleColor(ImGuiCol.Text, ColText);
        ImGui.SetCursorPos(new Vector2(fieldX, y));
        ImGui.Text("Seed (leave blank for random)");
        ImGui.PopStyleColor();
        y += labelH;
        ImGui.SetCursorPos(new Vector2(fieldX, y));
        ImGui.SetNextItemWidth(fieldW);
        ImGui.InputText("##seed", mSeedBuffer, (uint)mSeedBuffer.Length);
        y += inputH + rowGap;

        PushNormalBtn();
        ImGui.SetCursorPos(new Vector2(fieldX, y));
        if (GuiTextures.Button($"Difficulty: {mNewWorldDifficulty} >##difficulty", new Vector2(fieldW, BUTTON_HEIGHT)))
        {
            ClickSound();
            mNewWorldDifficulty = (Difficulty)(((int)mNewWorldDifficulty + 1) % 4);
        }
        PopBtn();
        y += BUTTON_HEIGHT + rowGap;

        ImGui.SetCursorPos(new Vector2(fieldX, y));
        ImGui.PushStyleColor(ImGuiCol.Text, ColText);
        ImGui.PushStyleColor(ImGuiCol.CheckMark, ColText);
        ImGui.PushStyleColor(ImGuiCol.FrameBg, ColFrame);
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, ColFrameHover);
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive, ColFrameActive);

        if (ImGui.Checkbox("##creative", ref mIsCreative))
        {
            ClickSound();
        }

        ImGui.SameLine();
        ImGui.Text("Creative Mode");
        ImGui.PopStyleColor(5);
        y += BUTTON_HEIGHT + bigGap;

        PushNormalBtn();
        ImGui.SetCursorPos(new Vector2(fieldX, y));
        if (GuiTextures.Button("Create", new Vector2(fieldW, BUTTON_HEIGHT)))
        {
            ClickSound();
            string worldName = Serialization.UniqueWorldName(GetStringFromBuffer(mWorldNameBuffer));
            Serialization.WorldName = worldName;
            int? seed = Serialization.ParseSeed(GetStringFromBuffer(mSeedBuffer));
            Serialization.CreateWorld(worldName, seed, isCreative: mIsCreative, difficulty: mNewWorldDifficulty);
            OnStartGame?.Invoke(GameSettings.SfxVolume, GameSettings.MusicVolume, mIsCreative);
        }
        PopBtn();
        y += BUTTON_HEIGHT + rowGap;

        PushNormalBtn();
        ImGui.SetCursorPos(new Vector2(fieldX, y));
        if (GuiTextures.Button("Cancel", new Vector2(fieldW, BUTTON_HEIGHT)))
        {
            ClickSound();
            mAreWorldsLoaded = false;
            mCurrentState = MainMenuState.WorldSelection;
        }
        PopBtn();

        ImGui.End();
    }
}
