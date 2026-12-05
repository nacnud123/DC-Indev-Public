using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using Silk.NET.Input;
using DCI.Audio;
using DCI.BlockEntities;
using DCI.GameEntity;
using DCI.Particles;
using DCI.Rendering;
using DCI.Saving;
using DCI.Terrain;
using DCI.Terrain.Infinite;
using DCI.Items;
using DCI.Net;
using ImGuiNET;
using DCI.UI;
using DCI.Utils;
using System.Linq;
using SilkKey = Silk.NET.Input.Key;
using SilkMouseButton = Silk.NET.Input.MouseButton;
using Shader = DCI.Rendering.Shader;

namespace DCI.Core;

/// <summary>Owns every engine subsystem; screens and renderers are handed it when they're created</summary>
public partial class Game : IDisposable, IGameContext
{
    #region Vars

    private IWindow mWindow = null!;
    private IInputContext mInputContext = null!;
    private IKeyboard mKeyboard = null!;
    private IMouse mMouse = null!;

    private readonly HashSet<SilkKey> mPressedThisFrame = new();
    private readonly HashSet<SilkMouseButton> mMouseButtonsPressed = new();
    private System.Numerics.Vector2 mMousePosition;
    private System.Numerics.Vector2 mLastMousePos;
    private bool mIsFirstMouse = true;

    private World mWorld = null!;
    private Player mPlayer = null!;
    private TickSystem mTickSystem = null!;
    private MobSpawner mMobSpawner = null!;

    public World GetWorld => mWorld;

    private Shader mShader = null!;
    private GameRenderer mRenderer = null!;
    public Texture WorldTexture { get; private set; } = null!;
    public Texture ItemTexture { get; private set; } = null!;
    public Texture IconsTexture { get; private set; } = null!;
    public Texture PaintingsTexture { get; private set; } = null!;
    public ParticleSystem ParticleSystem { get; private set; } = null!;
    private BlockIconRenderer mBlockIconRenderer = null!;

    private ImGuiController mImGuiController = null!;
    private PauseScreen mPauseScreen = null!;
    private LoadingScreen mLoadingScreen = null!;
    private MainMenuScreen mMainMenuScreen = null!;
    private InventoryScreen mInventoryScreen = null!;
    private CreativeInventoryScreen mCreativeInventoryScreen = null!;
    private CraftingScreen mCraftingScreen = null!;
    private FurnaceScreen mFurnaceScreen = null!;
    private ContainerScreen mChestScreen = null!;
    private ContainerScreen mDispenserScreen = null!;
    private ContainerScreen mDoubleChestScreen = null!;
    private DeathScreen mDeathScreen = null!;
    private readonly ErrorScreen mErrorScreen = new();
    private ChatScreen mChatScreen = null!;
    private SignEditScreen mSignEditScreen = null!;
    private ConnectingScreen mConnectingScreen = null!;
    private DisconnectedScreen mDisconnectedScreen = null!;
    private Hotbar mHotbar = null!;
    private HudScreen mHudScreen = null!;
    private DebugScreen mDebugScreen = null!;
    private PlayerInventory mInventory = null!;
    private AchievementsScreen mAchievementsScreen = null!;
    private AchievementToast mAchievementToast = null!;

    private ClientNetwork? mNetwork;

    private ClientNetwork? mConnecting;

    private volatile bool mIsLoginComplete;

    private NetworkChunkSource? mChunkSource;

    public string PlayerName => mMainMenuScreen?.PlayerName ?? "Player";

    internal Hotbar Hotbar => mHotbar;
    public PlayerInventory? PlayerInventory => mInventory;
    public bool IsCreative { get; private set; }
    public Difficulty Difficulty { get; set; } = Difficulty.Normal;

    private bool mIsWireframeMode;
    private bool mIsCursorGrabbed = true;
    private bool mShowDebugOverlay;
    private long mWorldSeed;

    private double mFpsTimer;
    private int mFrameCount;
    private int mTickCount;
    private long mGameTicks;
    private int mLastFps;
    private int mLastTps;

    private int mLoadingFrames;
    private WorldGenSettings mWorldGenSettings = WorldGenSettings.Build(0);

    public WorldGenSettings GetWorldGenSettings => mWorldGenSettings;

    private AudioManager mAudioManager;
    public AudioManager AudioManager => mAudioManager;

    /// <summary>Normalized position in the day/night cycle, in [0,1): 0=dawn, 0.25=noon, 0.5=dusk, 0.75=midnight.</summary>
    private float mTimeOfDay = 0.0f;

    private const float DAY_LENGTH = 1200f;
    private const int MIN_SIMULATED_CHUNKS = 8;

    private const int BARE_HAND_DAMAGE = 1;
    public float TimeOfDay => mTimeOfDay;

    public void SetTimeOfDay(float t) => mTimeOfDay = t - MathF.Floor(t);

    private Vector3 mSpawnPos;

    private PlayerInput mPendingInput;
    private bool mWasInputSampledThisFrame;

    private const float PLACE_INTERVAL = 4f / TickSystem.TPS;
    private const float SWING_INTERVAL = 6f / TickSystem.TPS;
    private float mPlaceCooldown;

    private const float AUTOSAVE_SECONDS = 120f;
    private float mAutosaveTimer;
    private float mSwingCooldown;
    private bool mHasHitEntity;
    private PlayerArm? mPlayerArm;
    public Player GetPlayer => mPlayer;

    private bool mIsScreenshotRequested;

    private Random mGameRandom = new();
    public Random GameRandom => mGameRandom;

    private AsciiFramebuffer mAsciiFbo = null!;
    private Shader mAsciiShader = null!;
    private readonly Dictionary<PostEffect, Shader> mPostShaders = new();
    private float mPostTime;
    private FullscreenQuad mFsQuad = null!;
    private uint mAsciiAtlas;
    private int mAsciiCharCount;
    public PostEffect Effect { get; set; } = PostEffect.None;

    private const float SLEEP_MAX_DARKNESS = 0.95f;

    public void ApplySettings()
    {
        mAudioManager.SfxVol = GameSettings.SfxVolume;

        if (mAudioManager.MusicVol != GameSettings.MusicVolume)
        {
            mAudioManager.MusicVol = GameSettings.MusicVolume;
            mAudioManager.UpdateBackgroundMusicVolume();
        }

        Effect = GameSettings.Effect;

        if (ChunkMeshBuilder.UseFancyGrass != GameSettings.UseFancyGraphics)
        {
            ChunkMeshBuilder.UseFancyGrass = GameSettings.UseFancyGraphics;
            mWorld?.MarkAllChunksDirty();
        }

        if (mPlayer == null)
            return;

        var cam = mPlayer.Camera;
        cam.Sensitivity = GameSettings.Sensitivity;
        cam.BaseFov = GameSettings.Fov;
        cam.SprintFovMult = GameSettings.HasSprintFovKick ? 1.15f : 1f;
        cam.RenderDistance = GameSettings.RenderDistance;
        if (mWorld != null && !IsMultiplayer)
            mWorld.ViewDistanceChunks = Math.Max(GameSettings.RenderDistance / Chunk.WIDTH + 1, MIN_SIMULATED_CHUNKS);
        cam.UseViewBobbing = GameSettings.UseViewBobbing;
        cam.InvertMouse = GameSettings.InvertMouse;
    }

    public void SetUiScale(float uiScale)
    {
        UIHelper.UI_SCALE = uiScale;
        mImGuiController?.ApplyUiScale(uiScale);
    }

    public GameState CurrentState { get; private set; }

    private void AccumulatePlayerInput()
    {
        mPendingInput.IsMovingForward = IsKeyDown(Keybindings.MoveForward);
        mPendingInput.IsMovingBack = IsKeyDown(Keybindings.MoveBack);
        mPendingInput.IsMovingLeft = IsKeyDown(Keybindings.MoveLeft);
        mPendingInput.IsMovingRight = IsKeyDown(Keybindings.MoveRight);
        mPendingInput.IsJumpHeld = IsKeyDown(Keybindings.Jump);
        mPendingInput.IsSprinting = IsKeyDown(Keybindings.Sprint);
        mPendingInput.IsSneaking = IsKeyDown(Keybindings.Sneak);
        mPendingInput.IsDescending = IsKeyDown(Keybindings.Sneak);

        mPendingInput.IsJumpPressed |= IsKeyPressed(Keybindings.Jump);
        mPendingInput.IsTogglingFly |= IsKeyPressed(Keybindings.ToggleFly);

        mWasInputSampledThisFrame = true;
    }

    #region IGameContext

    // Explicit: Common sees the narrow interfaces; client code still gets the concrete types back
    IAudioManager IGameContext.AudioManager => mAudioManager;
    IParticleSpawner IGameContext.ParticleSystem => ParticleSystem;
    IHotbar? IGameContext.Hotbar => mHotbar;

    #endregion

    #endregion

    public bool IsKeyPressed(SilkKey key) => mPressedThisFrame.Contains(key);
    public bool IsKeyDown(SilkKey key) => mKeyboard?.IsKeyPressed(key) ?? false;
    public bool IsMouseButtonPressed(SilkMouseButton button) => mMouseButtonsPressed.Contains(button);
    public bool IsMouseButtonDown(SilkMouseButton button) => mMouse?.IsButtonPressed(button) ?? false;

    public Game(int width, int height, string title)
    {
        mGameRandom = new Random();
        mAudioManager = new AudioManager();

        var options = WindowOptions.Default;
        options.Size = new Silk.NET.Maths.Vector2D<int>(width, height);
        options.Title = title;
        options.API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.Default,
            new APIVersion(3, 3));
        options.VSync = true;

        mWindow = Window.Create(options);
        mWindow.Load += OnLoad;
        mWindow.Update += OnUpdateFrame;
        mWindow.Render += OnRenderFrame;
        mWindow.Resize += OnResize;
        mWindow.Closing += OnUnload;
        mWindow.FocusChanged += OnFocusChanged;
    }

    public void Run()
    {
        mWindow.Run();
        mWindow.Dispose();
    }

    public void Close() => mWindow.Close();

    public void NotifyVariantChanged(Entity entity)
    {
    }

    public void NotifyArmSwing(Entity entity)
    {
    }
}