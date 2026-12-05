using ImGuiNET;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using DCI.Core;
using DCI.Rendering;

namespace DCI.UI;

public class AchievementsScreen
{
    public event Action? OnBack;

    private const float CELL_W = 120F, CELL_H = 80F, NODE = 44F, ICON = 32f;
    
    private static readonly uint Gold = Color(0.95f, 0.78f, 0.25f);
    private static readonly uint White = Color(0.9f, 0.9f, 0.9f);
    private static readonly uint Dim = Color(0.35f, 0.35f, 0.35f);
    private static readonly uint NodeFill = Color(0.12f, 0.12f, 0.12f, 0.9f);
    
    private readonly BlockIconRenderer mIcons;
    private readonly Texture mItemTexture;
    private readonly Dictionary<AchievementId, Vector2> mGrid = BuildLayout();
    private readonly Vector2 mGridSize;

    private readonly Game mGame;

    public AchievementsScreen(Game game, BlockIconRenderer icons, Texture itemTexture)
    {
        mGame = game;
        mIcons = icons;
        mItemTexture = itemTexture;
        mGridSize = new Vector2(mGrid.Values.Max(p => p.X) + 1, mGrid.Values.Max(p => p.Y) + 1);
    }

    private static Dictionary<AchievementId, Vector2> BuildLayout()
    {
        var children = Achievements.All.ToLookup(a => a.Parent);
        var grid = new Dictionary<AchievementId, Vector2>();
        float nextRow = 0;

        float Place(Achievement a, int column)
        {
            var kids = children[a.Id].ToList();
            float row = kids.Count == 0 ? nextRow++ : kids.Select(k => Place(k, column + 1)).Average();
            grid[a.Id] = new Vector2(column, row);
            return row;
        }

        foreach (var root in children[null])
        {
            Place(root, 0);
        }

        return grid;
    }
    
        public void Render(AchievementTracker tracker)
    {
        var display = ImGui.GetIO().DisplaySize;
        ImGui.SetNextWindowPos(Vector2.Zero);
        ImGui.SetNextWindowSize(display);

        var flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
                    ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse |
                    ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.NoFocusOnAppearing;

        ImGui.PushStyleColor(ImGuiCol.WindowBg, new Vector4(0f, 0f, 0f, 0.75f));
        ImGui.Begin("Achievements", flags);

        float scale = UIHelper.UI_SCALE;
        var cell = new Vector2(CELL_W, CELL_H) * scale;
        var origin = (display - mGridSize * cell) * 0.5f + new Vector2(0f, 20f * scale);
        Vector2 Centre(AchievementId id) => origin + (mGrid[id] + new Vector2(0.5f)) * cell;

        int got = Achievements.All.Count(a => tracker.Has(a.Id));
        ImGui.PushFont(ImGuiController.FontLarge);
        string title = $"Achievements  {got} / {Achievements.All.Count}";
        ImGui.SetCursorPos(new Vector2((display.X - ImGui.CalcTextSize(title).X) * 0.5f, origin.Y - 60f * scale));
        ImGui.TextColored(UITheme.Text, title);
        ImGui.PopFont();

        var draw = ImGui.GetWindowDrawList();

        foreach (var a in Achievements.All)
        {
            if (a.Parent is not { } parent)
                continue;

            var from = Centre(parent) + new Vector2(NODE * 0.5f * scale, 0f);
            var to = Centre(a.Id) - new Vector2(NODE * 0.5f * scale, 0f);
            float midX = (from.X + to.X) * 0.5f;
            uint color = StateColor(tracker, a);
            draw.AddLine(from, new Vector2(midX, from.Y), color, 2f);
            draw.AddLine(new Vector2(midX, from.Y), new Vector2(midX, to.Y), color, 2f);
            draw.AddLine(new Vector2(midX, to.Y), to, color, 2f);
        }

        Achievement? hovered = null;
        foreach (var a in Achievements.All)
        {
            var c = Centre(a.Id);
            var half = new Vector2(NODE * 0.5f * scale);
            uint color = StateColor(tracker, a);
            bool locked = color == Dim;

            draw.AddRectFilled(c - half, c + half, NodeFill, 4f);
            draw.AddRect(c - half, c + half, color, 4f, ImDrawFlags.None, 2f);
            float icon = ICON * scale;
            ItemIcons.DrawItem(draw, mIcons, mItemTexture, a.Icon, c.X - icon * 0.5f, c.Y - icon * 0.5f, icon, locked ? 0.35f : 1f);

            var nameSize = ImGui.CalcTextSize(a.Name);
            draw.AddText(new Vector2(c.X - nameSize.X * 0.5f, c.Y + half.Y + 2f), color, a.Name);

            if (ImGui.IsMouseHoveringRect(c - half, c + half))
                hovered = a;
        }

        if (hovered != null)
        {
            ImGui.BeginTooltip();
            ImGui.Text(hovered.Name);
            ImGui.TextColored(new Vector4(0.75f, 0.75f, 0.75f, 1f), hovered.Description);
            if (!tracker.Has(hovered.Id) && hovered.Parent is { } need && !tracker.Has(need))
            {
                ImGui.TextColored(new Vector4(0.9f, 0.4f, 0.4f, 1f), $"Needs {Achievements.Get(need).Name} first");
            }
            ImGui.EndTooltip();
        }

        var buttonSize = new Vector2(180f, 40f) * scale;
        ImGui.SetCursorPos(new Vector2((display.X - buttonSize.X) * 0.5f, display.Y - buttonSize.Y - 30f * scale));
        if (GuiTextures.Button("Done", buttonSize))
        {
            mGame.AudioManager.PlayAudio("Resources/Audio/UI/Click1.ogg", mGame.AudioManager.SfxVol, false);
            OnBack?.Invoke();
        }

        ImGui.End();
        ImGui.PopStyleColor();
    }

    private static uint StateColor(AchievementTracker tracker, Achievement a) =>
        tracker.Has(a.Id) ? Gold
        : a.Parent is not { } parent || tracker.Has(parent) ? White
        : Dim;

    private static uint Color(float r, float g, float b, float a = 1f) =>
        ImGui.ColorConvertFloat4ToU32(new Vector4(r, g, b, a));
}