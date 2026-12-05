using ImGuiNET;
using System.Numerics;
using Silk.NET.Input;
using DCI.Core;

namespace DCI.UI;

public partial class MainMenuScreen
{
    private BlockLogo? mLogo;

    private static readonly string GameVersion =
        typeof(MainMenuScreen).Assembly
            .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>()
            .FirstOrDefault()?.InformationalVersion ?? "?";

    /// <summary>Renders the title screen: game title, splash text, nav buttons, and a keybindings reference list.</summary>
    private void RenderTitleScreen(ImGuiWindowFlags windowFlags)
    {
        ImGui.Begin("TitleScreenMainMenu", windowFlags);

        var windowSize = ImGui.GetWindowSize();
        var cx = windowSize.X * 0.5f;
        var cy = windowSize.Y * 0.5f;

        ImGui.SetCursorPos(new Vector2(12, 8));
        ImGui.PushStyleColor(ImGuiCol.Text, ColTextDim);
        ImGui.Text($"Version {GameVersion}\nBy: Duncan Armstrong");
        ImGui.PopStyleColor();

        const int BUTTON_COUNT = 4;
        float rowH = BUTTON_HEIGHT + BUTTON_SPACING;
        float bx = cx - BUTTON_WIDTH * 0.5f;
        float by = cy - (BUTTON_COUNT * rowH - BUTTON_SPACING) * 0.5f + 30f;

        // Laid out upward from the buttons: splash just above them, the logo above that, shrunk if the window is short
        float s = UIHelper.UI_SCALE;
        var ss = ImGui.CalcTextSize(mCurrentSplash);
        float splashY = by - ss.Y - 14f * s;
        float logoBottom = splashY - 6f * s;
        float logoW = MathF.Min(MathF.Min(640f * s, windowSize.X - 32f), (logoBottom - 48f * s) * BlockLogo.ASPECT);
        if (logoW > 0f)
        {
            mLogo ??= new BlockLogo(mGame.WorldTexture);
            mLogo.Draw(ImGui.GetIO().DeltaTime, cx, logoBottom - logoW / BlockLogo.ASPECT, logoW);
        }

        ImGui.SetCursorPos(new Vector2(cx - ss.X * 0.5f, splashY));
        ImGui.PushStyleColor(ImGuiCol.Text, ColTextDim);
        ImGui.Text(mCurrentSplash);
        ImGui.PopStyleColor();

        Vector2 Slot(int index) => new(bx, by + rowH * index);

        PushNormalBtn();
        ImGui.SetCursorPos(Slot(0));
        if (GuiTextures.Button("Start", new Vector2(BUTTON_WIDTH, BUTTON_HEIGHT)))
        {
            ClickSound();
            mAreWorldsLoaded = false;
            mSelectedWorld = -1;
            mCurrentState = MainMenuState.WorldSelection;
        }

        PopBtn();

        PushNormalBtn();
        ImGui.SetCursorPos(Slot(1));
        if (GuiTextures.Button("Multiplayer", new Vector2(BUTTON_WIDTH, BUTTON_HEIGHT)))
        {
            ClickSound();
            LoadRecentServers();
            LoadUsername();
            mCurrentState = MainMenuState.Multiplayer;
        }

        PopBtn();

        PushNormalBtn();
        ImGui.SetCursorPos(Slot(2));
        if (GuiTextures.Button("Options", new Vector2(BUTTON_WIDTH, BUTTON_HEIGHT)))
        {
            ClickSound();
            mCurrentState = MainMenuState.Options;
        }

        PopBtn();

        PushRedBtn();
        ImGui.SetCursorPos(Slot(3));
        if (GuiTextures.Button("Quit", new Vector2(BUTTON_WIDTH, BUTTON_HEIGHT)))
        {
            ClickSound();
            OnTitleQuitGame?.Invoke();
        }

        PopBtn();

        ImGui.PushStyleColor(ImGuiCol.Text, ColTextDim);
        string[] controls =
        {
            $"{KeyName(Keybindings.MoveForward)} {KeyName(Keybindings.MoveBack)} {KeyName(Keybindings.MoveLeft)} {KeyName(Keybindings.MoveRight)}  -  Move",
            "LMB  -  Break / Attack",
            "RMB  -  Place block",
            "0-9  -  Select block",
            $"{KeyName(Keybindings.ResetPosition)}  -  Reset position",
            $"{KeyName(Keybindings.Wireframe)}  -  Wireframe",
            "Esc  -  Pause",
            $"{KeyName(Keybindings.ToggleCursor)}  -  Toggle cursor",
            $"{KeyName(Keybindings.ToggleFly)}  -  Fly / Instant break",
            $"{KeyName(Keybindings.Inventory)}  -  Inventory",
            $"{KeyName(Keybindings.Jump)}  -  Jump / Fly up",
            $"{KeyName(Keybindings.Sneak)}  -  Sneak / fly down",
            $"{KeyName(Keybindings.Sprint)}  -  Sprint",
            $"{KeyName(Keybindings.RenderDistUp)}/{KeyName(Keybindings.RenderDistDown)}  -  Render distance",
            $"{KeyName(Keybindings.HideUi)}  -  Hide UI",
            $"{KeyName(Keybindings.CameraScreenshot)}  -  Take screenshot",
            $"{KeyName(Keybindings.IsometricMap)}  -  Isometric map",
        };
        float lineH = ImGui.GetTextLineHeightWithSpacing();
        float totalH = controls.Length * lineH;
        float startY = windowSize.Y - totalH - 14f;

        for (int i = 0; i < controls.Length; i++)
        {
            ImGui.SetCursorPos(new Vector2(16f, startY + i * lineH));
            ImGui.Text(controls[i]);
        }

        ImGui.PopStyleColor();

        ImGui.End();
    }
}
