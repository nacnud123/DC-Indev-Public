using ImGuiNET;
using System.Numerics;
using DCI.Core;

namespace DCI.UI;

public partial class MainMenuScreen
{
    /// <summary>Renders the Options submenu: the shared <see cref="OptionsPanel"/> plus navigation to Keybindings and Texture Packs.</summary>
    private void RenderOptionsScreen(ImGuiWindowFlags flags)
    {
        ImGui.Begin("OptionsMenu", flags);

        var windowSize = ImGui.GetWindowSize();
        var cx = windowSize.X * 0.5f;
        var cy = windowSize.Y * 0.5f;

        DrawTitle("Options", cx);

        float s = UIHelper.UI_SCALE;
        float navGap = 14f * s;

        float formW = MathF.Min(520f * s, windowSize.X - 32f * s);
        float fieldW = formW - PANEL_PAD * 2;

        // Room between the title and the Back button; the options scroll if they don't fit in it
        float gap = 20f * s;
        float top = 30f + ImGuiController.FontLarge.FontSize + gap;
        float bottom = windowSize.Y - gap - BUTTON_HEIGHT - gap;
        float optionsH = OptionsPanel.HeightWithin(mGame, bottom - top - PANEL_PAD * 2 - navGap - BUTTON_HEIGHT);

        float formH = PANEL_PAD * 2 + optionsH + navGap + BUTTON_HEIGHT;

        float formX = cx - formW * 0.5f;
        float formY = Math.Max(top, cy - formH * 0.5f - gap);

        DrawPanel(formX, formY, formW, formH);

        float fieldX = formX + PANEL_PAD;
        float y = formY + PANEL_PAD;

        ImGui.PushStyleColor(ImGuiCol.Text, ColText);
        ImGui.SetCursorPos(new Vector2(fieldX, y));
        ImGui.BeginGroup();
        OptionsPanel.Draw(mGame, fieldW, optionsH);
        ImGui.EndGroup();
        ImGui.PopStyleColor();

        y += optionsH + navGap;
        float navW = (fieldW - BUTTON_SPACING) * 0.5f;
        PushNormalBtn();
        ImGui.SetCursorPos(new Vector2(fieldX, y));
        if (GuiTextures.Button("Keybindings", new Vector2(navW, BUTTON_HEIGHT)))
        {
            ClickSound();
            mCurrentState = MainMenuState.Keybindings;
        }

        // Main menu only: switching packs inside a world would leave stale item meshes (TexturePacks.md §5.2)
        ImGui.SetCursorPos(new Vector2(fieldX + navW + BUTTON_SPACING, y));
        if (GuiTextures.Button("Texture Packs", new Vector2(navW, BUTTON_HEIGHT)))
        {
            ClickSound();
            OpenTexturePacks();
        }
        PopBtn();

        float by = formY + formH + gap;
        PushNormalBtn();
        ImGui.SetCursorPos(new Vector2(cx - BUTTON_WIDTH * 0.5f, by));
        if (GuiTextures.Button("Back", new Vector2(BUTTON_WIDTH, BUTTON_HEIGHT)))
        {
            ClickSound();
            GameSettings.Save();
            mCurrentState = MainMenuState.Title;
        }
        PopBtn();

        ImGui.End();
    }
}
