using System.Diagnostics;
using ImGuiNET;
using System.Numerics;
using DCI.Core;

namespace DCI.UI;

public partial class MainMenuScreen
{
    private static float PACK_ROW_H => 52f * UIHelper.UI_SCALE;
    private static float PACK_ICON => 32f * UIHelper.UI_SCALE;

    private List<PackInfo>? mPacks;
    private readonly Dictionary<string, Texture> mPackIcons = new();
    /// <summary>Set by a click; ImGui draws at the end of a frame, so the apply waits one frame for "Applying..." to show first</summary>
    private PackInfo? mPendingPack;
    private bool mIsPendingDefault;
    private int mApplyDelay = -1;

    private void OpenTexturePacks()
    {
        mPacks = TexturePacks.Scan();
        foreach (var pack in mPacks)
        {
            if (LoadPackIcon(pack) is { } icon)
                mPackIcons[pack.Id] = icon;
        }

        mCurrentState = MainMenuState.TexturePacks;
    }

    private void CloseTexturePacks()
    {
        foreach (var icon in mPackIcons.Values)
        {
            icon.Dispose();
        }
        mPackIcons.Clear();
        mPacks = null;
        mCurrentState = MainMenuState.Options;
    }

    private static Texture? LoadPackIcon(PackInfo pack)
    {
        try
        {
            byte[]? png = null;
            if (pack.IconPath != null && File.Exists(pack.IconPath))
            {
                png = File.ReadAllBytes(pack.IconPath);
            }
            else if (pack.IconPath == null)
            {
                using var opened = pack.Open();
                if (opened.TryOpen("pack.png") is { } s)
                {
                    using (var ms = new MemoryStream())
                    {
                        s.CopyTo(ms);
                        png = ms.ToArray();
                    }
                }
            }

            return png != null ? Texture.LoadFromMemory(png) : null;
        }
        catch (Exception e)
        {
            Console.WriteLine($"[TexturePacks] No icon for {pack.Id}: {e.Message}");
            return null;
        }
    }

    private void RenderTexturePacksScreen(ImGuiWindowFlags flags)
    {
        if (mPacks == null)
        {
            OpenTexturePacks();
        }

        ImGui.Begin("TexturePacksMenu", flags);

        var windowSize = ImGui.GetWindowSize();
        var cx = windowSize.X * 0.5f;

        DrawTitle("Select Texture Pack", cx);

        float s = UIHelper.UI_SCALE;
        float gap = 20f * s;
        float panelW = MathF.Min(620f * s, windowSize.X - 32f * s);
        float top = 30f + ImGuiController.FontLarge.FontSize + gap;
        float bottom = windowSize.Y - gap - BUTTON_HEIGHT - gap;
        float panelH = bottom - top;
        float panelX = cx - panelW * 0.5f;

        DrawPanel(panelX, top, panelW, panelH);

        bool applying = mApplyDelay >= 0;
        if (applying && mApplyDelay-- == 0)
        {
            ApplyPendingPack();
        }

        ImGui.SetCursorPos(new Vector2(panelX + 1, top + PANEL_PAD));
        ImGui.BeginChild("PackList", new Vector2(panelW - 2, panelH - PANEL_PAD * 2), ImGuiChildFlags.None);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(0, 0));

        string active = GameSettings.TexturePack;
        DrawPackRow(0, "default", "Default", "The game's own textures", null, string.IsNullOrEmpty(active), panelW - 2,
            () => (mIsPendingDefault, mApplyDelay) = (true, 1));

        for (int i = 0; i < mPacks!.Count; i++)
        {
            var pack = mPacks[i];
            string about = pack.Author.Length > 0 ? $"{pack.Description}  ({pack.Author})" : pack.Description;
            bool isActive = string.Equals(pack.Id, active, StringComparison.OrdinalIgnoreCase);
            DrawPackRow(i + 1, pack.Id, pack.Name, about, mPackIcons.GetValueOrDefault(pack.Id), isActive, panelW - 2,
                () => (mPendingPack, mApplyDelay) = (pack, 1));
        }

        ImGui.PopStyleVar();
        ImGui.EndChild();

        float by = top + panelH + gap;
        float half = (panelW - BUTTON_SPACING) * 0.5f;
        PushNormalBtn();
        ImGui.SetCursorPos(new Vector2(panelX, by));
        if (GuiTextures.Button("Open Pack Folder", new Vector2(half, BUTTON_HEIGHT)))
        {
            ClickSound();
            OpenPackFolder();
        }

        ImGui.SetCursorPos(new Vector2(panelX + half + BUTTON_SPACING, by));
        if (GuiTextures.Button(applying ? "Applying..." : "Done", new Vector2(half, BUTTON_HEIGHT), !applying))
        {
            ClickSound();
            CloseTexturePacks();
        }
        PopBtn();

        ImGui.End();
    }

    private void DrawPackRow(int row, string id, string name, string about, Texture? icon, bool isActive, float width, Action onClick)
    {
        var drawList = ImGui.GetWindowDrawList();
        var origin = ImGui.GetWindowPos();
        float y = row * PACK_ROW_H;

        if (isActive || row % 2 == 0)
        {
            uint bg = isActive
                ? ImGui.ColorConvertFloat4ToU32(UITheme.RowSelected)
                : ImGui.ColorConvertFloat4ToU32(UITheme.RowStripe);
            drawList.AddRectFilled(new Vector2(origin.X, origin.Y + y), new Vector2(origin.X + width, origin.Y + y + PACK_ROW_H), bg);
        }

        ImGui.SetCursorPos(new Vector2(0, y));
        if (ImGui.Selectable($"##pack_{id}", isActive, ImGuiSelectableFlags.None, new Vector2(width, PACK_ROW_H)) && !isActive
            && mApplyDelay < 0)
        {
            ClickSound();
            onClick();
        }

        var min = ImGui.GetItemRectMin();
        float pad = (PACK_ROW_H - PACK_ICON) * 0.5f;
        var iconMin = new Vector2(min.X + pad, min.Y + pad);
        var iconMax = iconMin + new Vector2(PACK_ICON, PACK_ICON);
        if (icon != null)
        {
            drawList.AddImage(new IntPtr(icon.Handle), iconMin, iconMax, new Vector2(0, 1), new Vector2(1, 0));
        }
        else
        {
            drawList.AddRect(iconMin, iconMax, ImGui.ColorConvertFloat4ToU32(ColTextDim));
        }

        float textX = iconMax.X + pad;
        float line = ImGui.GetTextLineHeight();
        drawList.AddText(new Vector2(textX, min.Y + PACK_ROW_H * 0.5f - line), ImGui.ColorConvertFloat4ToU32(ColText), name);
        drawList.AddText(new Vector2(textX, min.Y + PACK_ROW_H * 0.5f), ImGui.ColorConvertFloat4ToU32(ColTextDim), about);
    }

    private void ApplyPendingPack()
    {
        var pack = mPendingPack;
        mPendingPack = null;
        mIsPendingDefault = false;

        try
        {
            mGame.ApplyTexturePack(pack?.Open());
        }
        catch (Exception e)
        {
            Console.WriteLine($"[TexturePacks] Could not use {pack?.Id}: {e.Message}");
            mGame.ApplyTexturePack(null);
        }
    }

    private static void OpenPackFolder()
    {
        string path = Path.GetFullPath(Assets.PACK_FOLDER);
        Directory.CreateDirectory(path);
        try
        {
            if (OperatingSystem.IsLinux())
            {
                Process.Start("xdg-open", path);
            }
            else
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
        }
        catch (Exception e)
        {
            Console.WriteLine($"[TexturePacks] Could not open {path}: {e.Message}");
        }
    }
}
