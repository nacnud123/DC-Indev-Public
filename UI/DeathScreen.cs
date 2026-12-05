using ImGuiNET;
using System;
using System.Numerics;
using DCI.Core;

namespace DCI.UI;

/// <summary>Fullscreen "You Died!" overlay shown when the player's health hits zero (<c>GameState.Died</c>).</summary>
public class DeathScreen
{
    private static readonly uint RedTop = ImGui.ColorConvertFloat4ToU32(new Vector4(0.38f, 0f, 0f, 0.4f));
    private static readonly uint RedBottom = ImGui.ColorConvertFloat4ToU32(new Vector4(0.63f, 0.19f, 0.19f, 0.65f));

    private readonly Game mGame;

    public DeathScreen(Game game) => mGame = game;

    public event Action OnReturnToMainMenu;

    public event Action? OnRespawn;

    /// <summary>Draws the fullscreen death overlay; called once per frame while dead.</summary>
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

        // Clear, so the red gradient below is all that covers the world
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Vector4.Zero);

        ImGui.Begin("DeathScreen", windowFlags);

        var winPos = ImGui.GetWindowPos();
        ImGui.GetWindowDrawList().AddRectFilledMultiColor(winPos, winPos + ImGui.GetWindowSize(),
            RedTop, RedTop, RedBottom, RedBottom);

        var windowSize = ImGui.GetWindowSize();
        var centerX = windowSize.X * 0.5f;
        var centerY = windowSize.Y * 0.5f;

        var titleText = "You Died!";
        ImGui.PushFont(ImGuiController.FontLarge);

        var titleSize = ImGui.CalcTextSize(titleText);
        ImGui.SetCursorPos(new Vector2(centerX - titleSize.X * 0.5f, centerY - 80f));
        // White, since red text would vanish into the red screen
        ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 1f, 1f, 1.0f));
        ImGui.Text(titleText);
        ImGui.PopStyleColor();

        ImGui.PopFont();

        // Beta's line; there every mob's score value is 0, so here it counts the mobs killed this life
        string scoreText = $"Score: {mGame.GetPlayer?.Score ?? 0}";
        var scoreSize = ImGui.CalcTextSize(scoreText);
        ImGui.SetCursorPos(new Vector2(centerX - scoreSize.X * 0.5f, centerY - 30f));
        ImGui.Text(scoreText);

        var buttonWidth = 180f;
        var buttonHeight = 44f;
        float buttonY = centerY + 20f;

        ImGui.SetCursorPos(new Vector2(centerX - buttonWidth * 0.5f, buttonY));

        if (GuiTextures.Button("Respawn", new Vector2(buttonWidth, buttonHeight)))
        {
            mGame.AudioManager.PlayAudio("Resources/Audio/UI/Click1.ogg",
                mGame.AudioManager.SfxVol, false);
            OnRespawn?.Invoke();
        }

        buttonY += buttonHeight + 12f;

        ImGui.SetCursorPos(new Vector2(centerX - buttonWidth * 0.5f, buttonY));

        if (GuiTextures.Button("Main Menu", new Vector2(buttonWidth, buttonHeight)))
        {
            mGame.AudioManager.PlayAudio("Resources/Audio/UI/Click1.ogg", mGame.AudioManager.SfxVol,
                false);
            OnReturnToMainMenu?.Invoke();
        }

        ImGui.End();

        ImGui.PopStyleColor();
    }
}