using ImGuiNET;
using System;
using System.Numerics;
using Silk.NET.Input;
using SilkKey = Silk.NET.Input.Key;
using DCI.Core;
using DCI.Saving;

namespace DCI.UI;

/// <summary>Main menu; this part holds shared state and helpers, each sub screen draws in its own file.</summary>
public partial class MainMenuScreen
{
    /// <summary>Which sub screen is active; drives the switch in Render.</summary>
    private enum MainMenuState
    {
        Title,
        WorldSelection,
        NewGame,
        Options,
        Keybindings,
        Multiplayer,
        TexturePacks
    }


    private static float BUTTON_WIDTH => 220f * UIHelper.UI_SCALE;
    private static float BUTTON_HEIGHT => 42f * UIHelper.UI_SCALE;
    private static float BUTTON_SPACING => 8f * UIHelper.UI_SCALE;
    private static float ROUNDING => 6f * UIHelper.UI_SCALE;
    private static float PANEL_PAD => 20f * UIHelper.UI_SCALE;

    private static readonly Vector4 ColBg = new(0.04f, 0.04f, 0.04f, 1f);
    private static readonly Vector4 ColText = UITheme.Text;
    private static readonly Vector4 ColTextDim = UITheme.TextDim;
    private static readonly Vector4 ColTextMuted = UITheme.TextMuted;
    private static readonly Vector4 ColCreative = new(0.85f, 0.75f, 0.25f, 1f);
    private static readonly Vector4 ColPanel = UITheme.Panel;
    private static readonly Vector4 ColPanelBorder = UITheme.PanelBorder;

    private static readonly Vector4 BtnNormal = UITheme.Frame;
    private static readonly Vector4 BtnNormalHover = UITheme.FrameHover;
    private static readonly Vector4 BtnNormalActive = UITheme.FrameActive;

    private static readonly Vector4 BtnRed = new(0.55f, 0.12f, 0.12f, 1f);
    private static readonly Vector4 BtnRedHover = new(0.70f, 0.18f, 0.18f, 1f);
    private static readonly Vector4 BtnRedActive = new(0.45f, 0.08f, 0.08f, 1f);

    private static readonly Vector4 BtnDisabled = new(0.18f, 0.18f, 0.18f, 1f);
    private static readonly Vector4 ColDisabledText = new(0.35f, 0.35f, 0.35f, 1f);

    private static readonly Vector4 ColFrame = UITheme.Frame;
    private static readonly Vector4 ColFrameHover = UITheme.FrameHover;
    private static readonly Vector4 ColFrameActive = UITheme.FrameActive;
    private static readonly Vector4 ColSliderGrab = UITheme.SliderGrab;
    private static readonly Vector4 ColSliderGrabAct = UITheme.SliderGrabActive;
    private static readonly Vector4 ColCheck = UITheme.Accent;
    private static readonly Vector4 ColHeader = UITheme.Header;
    private static readonly Vector4 ColHeaderHover = UITheme.HeaderHover;
    private static readonly Vector4 ColHeaderActive = UITheme.HeaderActive;
    private static readonly Vector4 ColScrollbar = UITheme.Scrollbar;
    private static readonly Vector4 ColScrollbarGrab = UITheme.ScrollbarGrab;
    private static readonly Vector4 ColScrollbarHover = UITheme.ScrollbarHover;
    private static readonly Vector4 ColScrollbarAct = UITheme.ScrollbarActive;
    private static readonly Vector4 ColSeparator = UITheme.Separator;

    /// <summary>Render order for the Keybindings screen rows; not declaration order of Keybindings.Action.</summary>
    private static readonly (string Label, Keybindings.Action Binding)[] BindingDefs =
    [
        ("Move Forward", Keybindings.Action.MoveForward),
        ("Move Back", Keybindings.Action.MoveBack),
        ("Move Left", Keybindings.Action.MoveLeft),
        ("Move Right", Keybindings.Action.MoveRight),
        ("Jump", Keybindings.Action.Jump),
        ("Sprint", Keybindings.Action.Sprint),
        ("Sneak", Keybindings.Action.Sneak),
        ("Toggle Fly", Keybindings.Action.ToggleFly),
        ("Inventory", Keybindings.Action.Inventory),
        ("Drop Item", Keybindings.Action.DropItem),
        ("Wireframe", Keybindings.Action.Wireframe),
        ("Reset Position", Keybindings.Action.ResetPosition),
        ("Toggle Cursor", Keybindings.Action.ToggleCursor),
        ("Hide UI", Keybindings.Action.HideUi),
        ("Screenshot", Keybindings.Action.CameraScreenshot),
        ("Isometric Map", Keybindings.Action.IsometricMap),
        ("Render Dist Up", Keybindings.Action.RenderDistUp),
        ("Render Dist Down", Keybindings.Action.RenderDistDown),
    ];

    internal int SfxVolume => GameSettings.SfxVolume;
    internal int MusicVolume => GameSettings.MusicVolume;
    private bool mIsCreative = false;
    private Difficulty mNewWorldDifficulty = Difficulty.Normal;

    private MainMenuState mCurrentState;

    public event Action OnTitleQuitGame = null!;
    public event Action<int, int, bool> OnStartGame = null!;

    public event Action<string>? OnJoinServer;
    private readonly byte[] mServerAddressBuffer = new byte[128];
    private readonly byte[] mUsernameBuffer = new byte[32];
    private List<string> mRecentServers = new();

    /// <summary>The server rejects duplicate names, so two clients on one LAN must not both send the default</summary>
    internal string PlayerName
    {
        get
        {
            string name = GetStringFromBuffer(mUsernameBuffer).Trim();
            return name.Length > 0 ? name : "Player";
        }
    }

    private List<string> mSplashText = new()
    {
        "Try not to crash!",
        "Pigs scare me",
        "Don't forget to eat your vegetables",
        "Hi Dillon",
        "Also try Volicar!",
        "Blocks all the way down",
        "New and original game",
        "Spong",
        "Hire me",
        "This is a splash text",
        "I hope you like it",
        "Star the GitHub repo",
        "Also try Project Soup!",
        "DA_RL on steam soon",
        "Play DA_RL",
        "Thanks ARoachIFoundOnMyPillow for textures!",
        "Thanks TheQuantumBlaze for textures!",
        "Will it ever leave Alpha? Maybe",
        "Watch out for bugs!",
        "Rip other Downward Ascent projects",
        "All the animals move at the same time",
        "It's a feature not a bug",
        "I have no idea what I'm doing"
    };

    private string mCurrentSplash;

    private int mSelectedWorld = -1;
    private bool mAreWorldsLoaded = false;
    private bool mShowDeleteConfirm = false;
    private bool mShowRename;
    private readonly byte[] mRenameBuffer = new byte[256];
    private readonly byte[] mWorldNameBuffer = new byte[256];
    private readonly byte[] mSeedBuffer = new byte[64];
    private List<WorldSaveData> mAvailableWorlds = new();

    private int mRebindingIndex = -1;

    private readonly Game mGame;

    public MainMenuScreen(Game game)
    {
        mGame = game;
        mCurrentSplash = mSplashText[mGame.GameRandom.Next(0, mSplashText.Count)];
        mCurrentState = MainMenuState.Title;
        SetInputBuffer(mWorldNameBuffer, "New World");
    }

    /// <summary>Draws the full screen menu window and the active sub screen.</summary>
    public void Render()
    {
        var io = ImGui.GetIO();
        var displaySize = io.DisplaySize;

        MenuBackground.Draw(inWorld: false);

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

        PushTheme();

        switch (mCurrentState)
        {
            case MainMenuState.Title:
                RenderTitleScreen(windowFlags);
                break;
            case MainMenuState.WorldSelection:
                RenderWorldSelectionScreen(windowFlags);
                break;
            case MainMenuState.NewGame:
                RenderNewGameScreen(windowFlags);
                break;
            case MainMenuState.Options:
                RenderOptionsScreen(windowFlags);
                break;
            case MainMenuState.Keybindings:
                RenderKeybindingsScreen(windowFlags);
                break;
            case MainMenuState.TexturePacks:
                RenderTexturePacksScreen(windowFlags);
                break;
            case MainMenuState.Multiplayer:
                RenderMultiplayerScreen(windowFlags);
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }

        PopTheme();
    }

    public void ResetToTitle()
    {
        mCurrentState = MainMenuState.Title;
        mSelectedWorld = -1;
        mAreWorldsLoaded = false;
        mShowDeleteConfirm = false;
        mCurrentSplash = mSplashText[mGame.GameRandom.Next(0, mSplashText.Count)];
        mLogo?.Replay();
    }

    public void RefreshWorldList()
    {
        mAvailableWorlds = Serialization.GetAllWorlds();
    }

    private void ClickSound()
    {
        mGame.AudioManager.PlayAudio("Resources/Audio/UI/Click1.ogg", GameSettings.SfxVolume);
    }

    private string KeyName(SilkKey key) => key switch
    {
        SilkKey.ShiftLeft => "L Shift",
        SilkKey.ShiftRight => "R Shift",
        SilkKey.ControlLeft => "L Ctrl",
        SilkKey.ControlRight => "R Ctrl",
        SilkKey.AltRight => "R Alt",
        SilkKey.AltLeft => "L Alt",
        SilkKey.Space => "Space",
        SilkKey.Tab => "Tab",
        SilkKey.Escape => "Esc",
        SilkKey.Enter => "Enter",
        SilkKey.Equal => "+",
        SilkKey.Minus => "-",
        _ => key.ToString()
    };

    private void DrawTitle(string text, float cx)
    {
        ImGui.PushFont(ImGuiController.FontLarge);
        var size = ImGui.CalcTextSize(text);
        ImGui.SetCursorPos(new Vector2(cx - size.X * 0.5f, 30f));
        ImGui.PushStyleColor(ImGuiCol.Text, ColText);
        ImGui.Text(text);
        ImGui.PopStyleColor();
        ImGui.PopFont();
    }

    private void DrawPanel(float x, float y, float w, float h)
    {
        var drawList = ImGui.GetWindowDrawList();
        var winPos = ImGui.GetWindowPos();
        var min = new Vector2(winPos.X + x, winPos.Y + y);
        var max = new Vector2(min.X + w, min.Y + h);

        drawList.AddRectFilled(min, max, ImGui.ColorConvertFloat4ToU32(ColPanel), ROUNDING);
        drawList.AddRect(min, max, ImGui.ColorConvertFloat4ToU32(ColPanelBorder), ROUNDING, ImDrawFlags.None, 1f);
    }

    private void PushNormalBtn()
    {
        ImGui.PushStyleColor(ImGuiCol.Button, BtnNormal);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, BtnNormalHover);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, BtnNormalActive);
    }

    private void PushRedBtn()
    {
        ImGui.PushStyleColor(ImGuiCol.Button, BtnRed);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, BtnRedHover);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, BtnRedActive);
    }

    /// <summary>Pops a button style; must match its push or ImGui's style stack breaks for the frame</summary>
    private void PopBtn()
    {
        ImGui.PopStyleColor(3);
    }

    private void PushDisableableBtn(bool enabled, bool red)
    {
        if (enabled)
        {
            if (red)
            {
                PushRedBtn();
            }
            else
            {
                PushNormalBtn();
            }
        }
        else
        {
            ImGui.PushStyleColor(ImGuiCol.Button, BtnDisabled);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, BtnDisabled);
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, BtnDisabled);
            ImGui.PushStyleColor(ImGuiCol.Text, ColDisabledText);
        }
    }

    /// <summary>Count differs (3 vs 4) since the disabled branch pushes an extra Text color; `enabled` must match the paired push</summary>
    private void PopDisableableBtn(bool enabled, bool _)
    {
        ImGui.PopStyleColor(enabled ? 3 : 4);
    }

    /// <summary>Must be paired 1:1 with PopTheme (same counts)</summary>
    private void PushTheme()
    {
        // Transparent so MenuBackground's dirt shows through the full screen windows
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.ChildBg, new Vector4(0, 0, 0, 0));
        ImGui.PushStyleColor(ImGuiCol.Border, ColPanelBorder);

        ImGui.PushStyleColor(ImGuiCol.FrameBg, ColFrame);
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, ColFrameHover);
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive, ColFrameActive);

        ImGui.PushStyleColor(ImGuiCol.SliderGrab, ColSliderGrab);
        ImGui.PushStyleColor(ImGuiCol.SliderGrabActive, ColSliderGrabAct);

        ImGui.PushStyleColor(ImGuiCol.CheckMark, ColCheck);

        ImGui.PushStyleColor(ImGuiCol.Header, ColHeader);
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, ColHeaderHover);
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, ColHeaderActive);

        ImGui.PushStyleColor(ImGuiCol.ScrollbarBg, ColScrollbar);
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrab, ColScrollbarGrab);
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrabHovered, ColScrollbarHover);
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrabActive, ColScrollbarAct);

        ImGui.PushStyleColor(ImGuiCol.Separator, ColSeparator);

        ImGui.PushStyleColor(ImGuiCol.Text, ColText);
        ImGui.PushStyleColor(ImGuiCol.TextDisabled, ColTextDim);

        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, ROUNDING);
        ImGui.PushStyleVar(ImGuiStyleVar.GrabRounding, ROUNDING);
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarRounding, ROUNDING);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, ROUNDING);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, ROUNDING);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 0f);

        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(8, 6));
    }

    /// <summary>Counts must exactly match PushTheme's Push calls or ImGui's style stack desyncs for the rest of the frame</summary>
    private void PopTheme()
    {
        ImGui.PopStyleVar(7);
        ImGui.PopStyleColor(19);
    }

    /// <summary>ImGui.InputText needs a fixed size, null terminated UTF8 buffer</summary>

    private void SetInputBuffer(byte[] buffer, string value)
    {
        Array.Clear(buffer, 0, buffer.Length);
        var bytes = System.Text.Encoding.UTF8.GetBytes(value);
        Array.Copy(bytes, buffer, Math.Min(bytes.Length, buffer.Length - 1));
    }

    private void ClearInputBuffer(byte[] buffer)
    {
        Array.Clear(buffer, 0, buffer.Length);
    }

    private string GetStringFromBuffer(byte[] buffer)
    {
        int length = Array.IndexOf(buffer, (byte)0);
        if (length < 0) length = buffer.Length;
        return System.Text.Encoding.UTF8.GetString(buffer, 0, length);
    }
}
