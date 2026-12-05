using ImGuiNET;
using DCI.Core;
using DCI.Rendering;

namespace DCI.UI;

/// <summary>The options form, drawn in ImGui's cursor flow so the main and pause menus show the same settings.</summary>
public static class OptionsPanel
{
    private const int ROWS = 11;
    private static readonly string[] DifficultyNames = Enum.GetNames<Difficulty>();

    private static int? sDraggedScale;

    public static float Height(Game game) => (ROWS + (ShowDifficulty(game) ? 1 : 0)) * ImGui.GetFrameHeightWithSpacing();

    public static float HeightWithin(Game game, float maxHeight) =>
        MathF.Min(Height(game), MathF.Max(maxHeight, ImGui.GetFrameHeightWithSpacing() * 3));

    private static bool ShowDifficulty(Game game) => game is { IsMultiplayer: false, CurrentState: not GameState.MainMenu };

    public static void Draw(Game game, float width, float maxHeight = float.MaxValue)
    {
        bool scrolls = Height(game) > maxHeight;
        if (scrolls)
        {
            ImGui.BeginChild("OptionsScroll", new System.Numerics.Vector2(width, HeightWithin(game, maxHeight)));
            width -= ImGui.GetStyle().ScrollbarSize;
        }

        DrawRows(game, width);

        if (scrolls)
        {
            ImGui.EndChild();
        }
    }

    private static void DrawRows(Game game, float width)
    {
        bool save = false;
        bool changed = false;
        float sliderW = width * 0.6f;

        ImGui.SetNextItemWidth(sliderW);
        changed |= ImGui.SliderInt("SFX Volume", ref GameSettings.SfxVolume, 0, 100, "%d%%");
        save |= ImGui.IsItemDeactivatedAfterEdit();

        ImGui.SetNextItemWidth(sliderW);
        changed |= ImGui.SliderInt("Music Volume", ref GameSettings.MusicVolume, 0, 100, "%d%%");
        save |= ImGui.IsItemDeactivatedAfterEdit();

        ImGui.SetNextItemWidth(sliderW);
        changed |= ImGui.SliderFloat("Mouse Sensitivity", ref GameSettings.Sensitivity,
            GameSettings.MIN_SENSITIVITY, GameSettings.MAX_SENSITIVITY, "%.2f");
        save |= ImGui.IsItemDeactivatedAfterEdit();

        ImGui.SetNextItemWidth(sliderW);
        changed |= ImGui.SliderInt("Field of View", ref GameSettings.Fov, GameSettings.MIN_FOV, GameSettings.MAX_FOV, "%d");
        save |= ImGui.IsItemDeactivatedAfterEdit();

        ImGui.SetNextItemWidth(sliderW);
        int step = GameSettings.RenderDistanceStep;
        if (ImGui.Combo("Render Distance", ref step, GameSettings.RENDER_DISTANCE_NAMES, 4))
        {
            GameSettings.RenderDistance = 256 >> step;
            changed = save = true;
        }
        
        int effect = (int)GameSettings.Effect;
        ImGui.SetNextItemWidth(sliderW);
        if (ImGui.Combo("Shader", ref effect, PostEffects.Names, PostEffects.Names.Length))
        {
            GameSettings.Effect = (PostEffect)effect;
            changed = save = true;
        }


        // Applied on release, not while dragging: rebuilding ImGui's fonts every frame of a drag would stall the UI
        int scale = sDraggedScale ?? (GameSettings.UiScale > 0 ? GameSettings.UiScale : Math.Clamp((int)MathF.Round(UIHelper.UI_SCALE), 1, 4));
        ImGui.SetNextItemWidth(sliderW);
        ImGui.SliderInt("UI Scale", ref scale, 1, 4, "%d");
        sDraggedScale = ImGui.IsItemActive() ? scale : null;
        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            GameSettings.UiScale = scale;
            game.SetUiScale(scale);
            save = true;
        }

        if (ShowDifficulty(game))
        {
            int difficulty = (int)game.Difficulty;
            ImGui.SetNextItemWidth(sliderW);
            if (ImGui.Combo("Difficulty", ref difficulty, DifficultyNames, DifficultyNames.Length))
                game.Difficulty = (Difficulty)difficulty;
        }

        // SameLine's offset counts from the enclosing group, which both menus start at the panel edge, so place the column directly
        float column = ImGui.GetCursorPosX() + width * 0.5f;
        void SecondColumn()
        {
            ImGui.SameLine();
            ImGui.SetCursorPosX(column);
        }

        if (ImGui.Checkbox("Sprint FOV Kick", ref GameSettings.HasSprintFovKick))
            changed = save = true;

        if (ImGui.Checkbox("Fancy Graphics", ref GameSettings.UseFancyGraphics))
            changed = save = true;
        SecondColumn();
        if (ImGui.Checkbox("Dynamic Lighting", ref GameSettings.UseDynamicLighting))
            changed = save = true;

        if (ImGui.Checkbox("View Bobbing", ref GameSettings.UseViewBobbing))
            changed = save = true;
        SecondColumn();
        if (ImGui.Checkbox("Invert Mouse", ref GameSettings.InvertMouse))
            changed = save = true;
        if (ImGui.Checkbox("Enable clouds", ref GameSettings.EnableClouds))
            changed = save = true;

        if (changed)
        {
            game.ApplySettings();
        }

        if (save)
        {
            GameSettings.Save();
        }
    }
}
