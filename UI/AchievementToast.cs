using System.Numerics;
using ImGuiNET;
using DCI.Audio;
using DCI.Core;
using DCI.Items;
using DCI.Rendering;

namespace DCI.UI;

/// <summary>Achievements and newly started songs slide in at the top left one at a time, wait, then slide back out</summary>
public class AchievementToast
{
    /// <summary>One toast: a null Icon draws the particles.png note instead of an item</summary>
    private sealed record Entry(string Header, string Title, ItemStack? Icon, uint Accent);

    private const float SLIDE_SECONDS = .35F;
    private const float HOLD_SECONDS = 3f;
    private const float TOTAL_SECONDS = SLIDE_SECONDS * 2f + HOLD_SECONDS;

    private const string HEADER = "Achievement Get!";

    private readonly float mMargin = 8f * UIHelper.UI_SCALE;
    private readonly float mPad = 6f * UIHelper.UI_SCALE;
    private readonly float mIcon = 32f * UIHelper.UI_SCALE;
    private readonly float mMinWidth = 200f * UIHelper.UI_SCALE;

    private static readonly uint Fill = Color(0.08f, 0.08f, 0.08f, 0.92f);
    private static readonly uint Gold = Color(0.95f, 0.78f, 0.25f);
    private static readonly uint White = Color(0.9f, 0.9f, 0.9f);
    private static readonly uint Blue = Color(0.45f, 0.75f, 1f);

    private readonly BlockIconRenderer mIcons;
    private readonly Texture mItemTexture;
    private readonly Texture mParticleTexture;
    private readonly Queue<Entry> mQueue = new();

    private Entry? mCurrent;
    private float mTime;

    private const int NOTE_CELL = 64;

    public AchievementToast(BlockIconRenderer icons, Texture itemTexture, Texture particleTexture)
    {
        mIcons = icons;
        mItemTexture = itemTexture;
        mParticleTexture = particleTexture;
    }
    
    public void ShowAchievement(Achievement achievement) =>
        mQueue.Enqueue(new Entry(HEADER, achievement.Name, achievement.Icon, Gold));

    public void ShowSong(MusicTrack t) =>
        mQueue.Enqueue(new Entry("Now Playing", $"{t.Title} - {t.Artist}", null, Blue));

    public void Clear()
    {
        mQueue.Clear();
        mCurrent = null;
    }

    public void Render(float dt, bool visible)
    {
        if (mCurrent == null)
        {
            if (!visible || !mQueue.TryDequeue(out var next))
                return;

            mCurrent = next;

            mTime = 0f;
        }

        mTime += dt;
        if (mTime > TOTAL_SECONDS)
        {
            mCurrent = null;
            return;
        }
        
        if(!visible)
            return;

        var size = BoxSize(mCurrent);
        float x = mMargin - (size.X + mMargin) * (1f - SlideAmount(mTime));
        var min = new Vector2(x, mMargin);
        var max = min + size;

        var draw = ImGui.GetForegroundDrawList();
        draw.AddRectFilled(min, max, Fill, 4f);
        draw.AddRect(min, max, mCurrent.Accent, 4f, ImDrawFlags.None, 2f);
        
        float iconY = min.Y + (size.Y - mIcon) * 0.5f;
        if (mCurrent.Icon is { } stack)
        {
            ItemIcons.DrawItem(draw, mIcons, mItemTexture, stack, min.X + mPad, iconY, mIcon);
        }
        else
        {
            DrawNote(draw, min.X + mPad, iconY, mIcon, mCurrent.Accent);
        }

        float lineH = ImGui.GetTextLineHeight();
        var text = new Vector2(min.X + mPad * 2f + mIcon, min.Y + (size.Y - lineH * 2f) * 0.5f);
        draw.AddText(text, mCurrent.Accent, mCurrent.Header);
        draw.AddText(text + new Vector2(0f, lineH), White, mCurrent.Title);
    }

    private Vector2 BoxSize(Entry e)
    {
        float textW = MathF.Max(ImGui.CalcTextSize(e.Header).X, ImGui.CalcTextSize(e.Title).X);
        float w = MathF.Max(mMinWidth, mPad * 3f + mIcon + textW);
        float h = MathF.Max(mIcon, ImGui.GetTextLineHeight() * 2f) + mPad * 2f;
        return new Vector2(w, h);
    }

    private static float SlideAmount(float time)
    {
        float t = time < SLIDE_SECONDS ? time / SLIDE_SECONDS :
            time > SLIDE_SECONDS + HOLD_SECONDS ? (TOTAL_SECONDS - time) / SLIDE_SECONDS : 1f;
        return 1f - MathF.Pow(1f - t, 3f);
    }
    
    private static uint Color(float r, float g, float b, float a = 1f) =>
        ImGui.ColorConvertFloat4ToU32(new Vector4(r, g, b, a));

    /// <summary>Draws the note particle tinted with color; v is flipped since textures load bottom row first</summary>
    private void DrawNote(ImDrawListPtr draw, float x, float y, float size, uint color)
    {
        const float CELL = 1f / 16f;
        int col = NOTE_CELL % 16, row = NOTE_CELL / 16;
        var uv0 = new Vector2(col * CELL, 1f - row * CELL);
        var uv1 = new Vector2((col + 1) * CELL, 1f - (row + 1) * CELL);
        draw.AddImage(new IntPtr(mParticleTexture.Handle), new Vector2(x, y), new Vector2(x + size, y + size), uv0, uv1, color);
    }
}