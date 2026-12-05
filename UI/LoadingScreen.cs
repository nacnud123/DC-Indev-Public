using ImGuiNET;
using System;
using System.Numerics;

namespace DCI.UI;

/// <summary>Full screen overlay shown while a world generates, loads or saves.</summary>
internal class LoadingScreen
{
    public readonly record struct Step(string Status, float Progress);

    private static readonly string[] Tips =
    [
        "Torches keep monsters from spawning nearby",
        "Sleeping in a bed skips the night",
        "Shamblers burn in daylight, Stalkers don't",
        "Gravel sometimes drops flint",
        "Hold sneak to stop yourself falling off edges",
    ];

    private Step mStep = new("Starting", 0f);

    private float mShown;
    private string mTip = Tips[0];
    private string mTitle = "Loading world";

    public void Begin(string title = "Loading world")
    {
        mTitle = title;
        mStep = new Step("Starting", 0f);
        mShown = 0f;
        mTip = Tips[Random.Shared.Next(Tips.Length)];
    }

    public void Show(Step step) => mStep = step;

    public void Render(float dt)
    {
        mShown += (mStep.Progress - mShown) * Math.Min(1f, dt * 8f);

        var display = ImGui.GetIO().DisplaySize;
        ImGui.SetNextWindowPos(Vector2.Zero);
        ImGui.SetNextWindowSize(display);

        var flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
                    ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse |
                    ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.NoFocusOnAppearing;

        ImGui.PushStyleColor(ImGuiCol.WindowBg, new Vector4(0f, 0f, 0f, 1f));
        ImGui.Begin("LoadingGame", flags);

        float cx = display.X * .5f, cy = display.Y * .5f;

        ImGui.PushFont(ImGuiController.FontLarge);
        CenteredText(mTitle, cy - 70f, UITheme.Text);
        ImGui.PopFont();

        CenteredText(mStep.Status, cy - 20f, new Vector4(0.85f, .85f, .85f, 1f));

        const float BAR_W = 360, BAR_H = 14f;
        var draw = ImGui.GetWindowDrawList();
        var min = new Vector2(cx - BAR_W * 0.5f, cy + 10f);
        var max = min + new Vector2(BAR_W, BAR_H);
        draw.AddRectFilled(min, max, ImGui.GetColorU32(UITheme.Frame));
        draw.AddRectFilled(min, new Vector2(min.X + BAR_W * Math.Clamp(mShown, 0f, 1f), max.Y),
            ImGui.GetColorU32(UITheme.Accent));
        draw.AddRect(min, max, ImGui.GetColorU32(UITheme.PanelBorder));

        CenteredText(mTip, display.Y - 60f, new Vector4(0.6f, 0.6f, 0.6f, 1f));

        ImGui.End();
        ImGui.PopStyleColor();
    }

    private static void CenteredText(string text, float y, Vector4 color)
    {
        var size = ImGui.CalcTextSize(text);
        ImGui.SetCursorPos(new Vector2((ImGui.GetWindowWidth() - size.X) * 0.5f, y));
        ImGui.TextColored(color, text);
    }
}