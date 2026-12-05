using ImGuiNET;
using System;
using System.Numerics;
using DCI.Core;

namespace DCI.UI;
/// <summary>See through pause overlay over the frozen world.</summary>
public class PauseScreen
{
    private readonly Game mGame;

    public PauseScreen(Game game) => mGame = game;

    public event Action OnPauseQuitGame;
    public event Action OnResumeGame;
    public event Action? OnOpenAchievements;

    private bool mShowOptions;

    public bool TryCloseOptions()
    {
        if (!mShowOptions)
            return false;

        mShowOptions = false;
        GameSettings.Save();
        return true;
    }

    /// <summary>Draws the pause overlay and its buttons. Called once per frame while paused.</summary>
    public void Render()
    {
        var io = ImGui.GetIO();
        var displaySize = io.DisplaySize;

        ImGui.SetNextWindowPos(Vector2.Zero);
        ImGui.SetNextWindowSize(displaySize);

        ImGuiWindowFlags windowFlags = ImGuiWindowFlags.NoTitleBar |
                                         ImGuiWindowFlags.NoResize |
                                         ImGuiWindowFlags.NoMove |
                                         ImGuiWindowFlags.NoCollapse |
                                         ImGuiWindowFlags.NoScrollbar |
                                         ImGuiWindowFlags.NoScrollWithMouse |
                                         ImGuiWindowFlags.NoBringToFrontOnFocus |
                                         ImGuiWindowFlags.NoFocusOnAppearing;

        ImGui.PushStyleColor(ImGuiCol.WindowBg, new Vector4(0.0f, 0.0f, 0.0f, 0.5f));

        ImGui.Begin("PauseGame", windowFlags);

        var windowSize = ImGui.GetWindowSize();
        float s = UIHelper.UI_SCALE;

        var centerX = windowSize.X * 0.5f;
        var centerY = windowSize.Y * 0.5f;

        var titleText = mShowOptions ? "Options" : "Pause";
        ImGui.PushFont(ImGuiController.FontLarge);

        var titleSize = ImGui.CalcTextSize(titleText);
        float titleY = mShowOptions ? 30f * s : centerY - 120f * s;
        ImGui.SetCursorPos(new Vector2(centerX - titleSize.X * 0.5f, titleY));
        ImGui.PushStyleColor(ImGuiCol.Text, UITheme.Text);
        ImGui.Text(titleText);
        ImGui.PopStyleColor();

        ImGui.PopFont();

        if (mShowOptions)
        {
            DrawOptionsPage(centerX, titleY + titleSize.Y + 20f * s, windowSize.Y);
            ImGui.End();
            ImGui.PopStyleColor();
            return;
        }

        var buttonWidth = 180f * s;
        var buttonHeight = 40f * s;
        var buttonSpacing = 12f * s;
        var buttonX = centerX - buttonWidth * 0.5f;
        var buttonY = centerY - 10f * s;
        var row = 0;

        ImGui.SetCursorPos(new Vector2(buttonX, buttonY + (buttonHeight + buttonSpacing) * row++));
        if (GuiTextures.Button("Resume Game", new Vector2(buttonWidth, buttonHeight)))
        {
            mGame.AudioManager.PlayAudio("Resources/Audio/UI/Click1.ogg", mGame.AudioManager.SfxVol, false);
            OnResumeGame?.Invoke();
        }

        ImGui.SetCursorPos(new Vector2(buttonX, buttonY + (buttonHeight + buttonSpacing) * row++));
        if (GuiTextures.Button("Options", new Vector2(buttonWidth, buttonHeight)))
        {
            mGame.AudioManager.PlayAudio("Resources/Audio/UI/Click1.ogg", mGame.AudioManager.SfxVol, false);
            mShowOptions = true;
        }
        
        ImGui.SetCursorPos(new Vector2(buttonX, buttonY + (buttonHeight + buttonSpacing) * row++));
        if (GuiTextures.Button("Achievements", new Vector2(buttonWidth, buttonHeight)))
        {
            mGame.AudioManager.PlayAudio("Resources/Audio/UI/Click1.ogg", mGame.AudioManager.SfxVol, false);
            OnOpenAchievements?.Invoke();
        }

        ImGui.SetCursorPos(new Vector2(buttonX, buttonY + (buttonHeight + buttonSpacing) * row++));
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.8f, 0.2f, 0.2f, 1.0f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.9f, 0.3f, 0.3f, 1.0f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, new Vector4(0.7f, 0.1f, 0.1f, 1.0f));

        if (GuiTextures.Button("Quit", new Vector2(buttonWidth, buttonHeight)))
        {
            mGame.AudioManager.PlayAudio("Resources/Audio/UI/Click1.ogg", mGame.AudioManager.SfxVol, false);
            OnPauseQuitGame?.Invoke();
        }

        ImGui.PopStyleColor(3);

        ImGui.End();

        ImGui.PopStyleColor();
    }

    private void DrawOptionsPage(float centerX, float top, float windowHeight)
    {
        float s = UIHelper.UI_SCALE;
        float panelW = MathF.Min(560f * s, ImGui.GetWindowSize().X - 32f * s);
        var backSize = new Vector2(180f * s, 40f * s);
        float gap = 16f * s;
        float height = OptionsPanel.HeightWithin(mGame, windowHeight - top - gap - backSize.Y - gap);
        float x = centerX - panelW * 0.5f;

        ImGui.SetCursorPos(new Vector2(x, top));
        ImGui.BeginGroup();
        OptionsPanel.Draw(mGame, panelW, height);
        ImGui.EndGroup();

        ImGui.SetCursorPos(new Vector2(centerX - backSize.X * 0.5f, top + height + gap));
        if (GuiTextures.Button("Back", backSize))
        {
            mGame.AudioManager.PlayAudio("Resources/Audio/UI/Click1.ogg", mGame.AudioManager.SfxVol, false);
            TryCloseOptions();
        }
    }
}
