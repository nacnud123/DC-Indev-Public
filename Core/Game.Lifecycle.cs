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

public partial class Game
{
    #region Life

    /// <summary>Runs once, after the window and GL context exist; everything needing a graphics context gets created here</summary>
    private void OnLoad()
    {
        GlContext.Gl = GL.GetApi(mWindow);

        // Bind the two seams Common reaches through before any of it runs
        GameContext.Bind(this);
        RenderBackend.Bind(GlRenderBackend.Active);

        // Before any UI class is built, since their pixel sizes come from UIHelper.UI_SCALE
        UIHelper.InitScale(mWindow.Size.Y);

        mInputContext = mWindow.CreateInput();
        mKeyboard = mInputContext.Keyboards.Count > 0
            ? mInputContext.Keyboards[0]
            : throw new Exception("No keyboard found");
        mMouse = mInputContext.Mice.Count > 0 ? mInputContext.Mice[0] : throw new Exception("No mouse found");

        // Silk.NET only reports presses as events, so record them here; they're cleared at the end of every Update
        mKeyboard.KeyDown += (kb, key, scancode) => mPressedThisFrame.Add(key);
        mKeyboard.KeyChar += (kb, c) => mImGuiController?.PressChar(c);
        mMouse.MouseDown += (mouse, button) => mMouseButtonsPressed.Add(button);
        mMouse.MouseMove += (mouse, pos) => { mMousePosition = pos; };
        mMouse.Scroll += (mouse, wheel) =>
        {
            if (CurrentState == GameState.Playing && mHotbar != null)
            {
                mHotbar.ScrollSlot(-(int)wheel.Y);
                var block = mHotbar.GetSelectedBlock();
                if (block.HasValue)
                {
                    mPlayer.SelectedBlock = block.Value;
                    mPlayer.SelectedMetadata = mHotbar.GetSelectedMetadata();
                }
            }

            mImGuiController?.MouseScroll(new Vector2(wheel.X, wheel.Y));
        };

        InitGl();
        GameSettings.Load();
        UseSavedTexturePack();
        LoadResources();
        InitUi();
        Keybindings.Load();

        if (GameSettings.UiScale > 0)
        {
            SetUiScale(GameSettings.UiScale);
        }

        ApplySettings();

        CurrentState = GameState.MainMenu;
        mMouse.Cursor.CursorMode = CursorMode.Normal;

        mAsciiFbo = new AsciiFramebuffer(mWindow.Size.X, mWindow.Size.Y);
        mAsciiShader = new Shader(File.ReadAllText("Shaders/ascii.vert"), File.ReadAllText("Shaders/ascii.frag"));
        mFsQuad = new FullscreenQuad();
        (mAsciiAtlas, mAsciiCharCount) = LoadAsciiAtlas();

        foreach (var e in Enum.GetValues<PostEffect>())
        {
            if(e == PostEffect.None)
                continue;
            mPostShaders[e] = e == PostEffect.Ascii
                ? mAsciiShader
                : new Shader(File.ReadAllText("Shaders/ascii.vert"), File.ReadAllText($"Shaders/{PostEffects.FileFor(e)}.frag"));
        }
        
    }

    private void OnResize(Silk.NET.Maths.Vector2D<int> size)
    {
        GlContext.Gl.Viewport(0, 0, (uint)size.X, (uint)size.Y);

        if (mPlayer != null)
            mPlayer.Camera.AspectRatio = size.X / (float)size.Y;

        mImGuiController?.WindowResized(size.X, size.Y);
    }

    private bool mIsUnloaded;

    private void OnUnload()
    {
        if (mIsUnloaded) 
            return;
        mIsUnloaded = true;

        if (!IsMultiplayer && mWorld != null)
            SaveWorldToDisk();

        mWorld?.Dispose();
        mShader?.Dispose();
        foreach (var s in mPostShaders.Values)
        {
            s.Dispose();
        }

        WorldTexture?.Dispose();
        ItemTexture?.Dispose();
        IconsTexture?.Dispose();
        GuiTextures.Dispose();
        PaintingsTexture?.Dispose();
        mBlockIconRenderer?.Dispose();
        ParticleSystem?.Dispose();
        mRenderer?.Dispose();

        EntityModel.DisposeAll();
        ArrowEntity.DisposeMesh();
        Entity.DisposeShader();

        mImGuiController?.Dispose();
    }

    public void Dispose()
    {
        OnUnload();
        mWindow?.Dispose();
    }

    #endregion

    #region Inits

    private void InitGl()
    {
        var gl = GlContext.Gl;

        unsafe
        {
            string glVersion = gl.GetStringS(StringName.Version);
            string glRenderer = gl.GetStringS(StringName.Renderer);
            string glVendor = gl.GetStringS(StringName.Vendor);

            // The core profile has no DEPTH_BITS query, so read the framebuffer attachment sizes instead
            gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
            gl.GetFramebufferAttachmentParameter(FramebufferTarget.Framebuffer, GLEnum.Depth,
                FramebufferAttachmentParameterName.FramebufferAttachmentDepthSize, out int depthBits);
            gl.GetFramebufferAttachmentParameter(FramebufferTarget.Framebuffer, GLEnum.Stencil,
                FramebufferAttachmentParameterName.FramebufferAttachmentStencilSize, out int stencilBits);

            Console.WriteLine($"[GL] Vendor: {glVendor}");
            Console.WriteLine($"[GL] Renderer: {glRenderer}");
            Console.WriteLine($"[GL] Version: {glVersion}");
            Console.WriteLine($"[GL] DepthBits: {depthBits}, StencilBits: {stencilBits}");
        }

        gl.ClearColor(0.5f, 0.7f, 1.0f, 1.0f);
        gl.Enable(EnableCap.DepthTest);
        gl.DepthFunc(DepthFunction.Lequal);
        gl.Enable(EnableCap.CullFace);
        gl.CullFace(TriangleFace.Back);
        gl.FrontFace(FrontFaceDirection.Ccw);
    }

    private void LoadResources()
    {
        mShader = new Shader(File.ReadAllText("Shaders/vertex.glsl"), File.ReadAllText("Shaders/fragment.glsl"));
        WorldTexture = Texture.LoadFromFile("Resources/world.png", isAtlas: true);
        ItemTexture = Texture.LoadFromFile("Resources/Items.png", isAtlas: true);
        IconsTexture = Texture.LoadFromFile("Resources/Icons.png");
        GuiTextures.Load();
        PaintingsTexture = Texture.LoadFromFile("Resources/Paintings.png");

        mBlockIconRenderer = new BlockIconRenderer();
        mBlockIconRenderer.Init(WorldTexture, ItemTexture);

        mTickSystem = new TickSystem();
        ParticleSystem = new ParticleSystem();

        mRenderer = new GameRenderer(this);
        mRenderer.Init(mShader, WorldTexture, PaintingsTexture, ParticleSystem);

        // Hand the atlases to the render backend since a GL texture can't be a static on a Common type
        GlRenderBackend.Active.SetAtlases(WorldTexture, ItemTexture);
        Entity.SharedRandom = mGameRandom;
        Entity.PlayStepSoundCallback = mAudioManager.PlayBlockContactSound;
    }

    /// <summary>Loads/creates the current save and constructs World/Player/inventory, restoring saved state</summary>
    private void InitUi()
    {
        mImGuiController = new ImGuiController(mWindow.Size.X, mWindow.Size.Y);
        mPauseScreen = new PauseScreen(this);
        mLoadingScreen = new LoadingScreen();
        mMainMenuScreen = new MainMenuScreen(this);
        mInventoryScreen = new InventoryScreen(this, mBlockIconRenderer, ItemTexture);
        mCreativeInventoryScreen = new CreativeInventoryScreen(this, mBlockIconRenderer, ItemTexture);
        mCraftingScreen = new CraftingScreen(this, mBlockIconRenderer, ItemTexture);
        mFurnaceScreen = new FurnaceScreen(this, mBlockIconRenderer, ItemTexture);
        mChestScreen = new ContainerScreen(this, mBlockIconRenderer, ItemTexture, WindowKind.Chest, columns: 9);
        mDoubleChestScreen = new ContainerScreen(this, mBlockIconRenderer, ItemTexture, WindowKind.DoubleChest, columns: 9);
        mDispenserScreen = new ContainerScreen(this, mBlockIconRenderer, ItemTexture, WindowKind.Dispenser, columns: 3);
        mAchievementsScreen = new AchievementsScreen(this, mBlockIconRenderer, ItemTexture);
        mAchievementToast = new AchievementToast(mBlockIconRenderer, ItemTexture, mRenderer.ParticleTexture);
        mAudioManager.MusicStarted += mAchievementToast.ShowSong;
        mSignEditScreen = new SignEditScreen();
        mSignEditScreen.OnSaved = SendSignText;
        mHudScreen = new HudScreen(this, IconsTexture);
        mDebugScreen = new DebugScreen();
        mDeathScreen = new DeathScreen(this);
        mChatScreen = new ChatScreen();
        mConnectingScreen = new ConnectingScreen();
        mDisconnectedScreen = new DisconnectedScreen();

        mPauseScreen.OnPauseQuitGame += ReturnToMainMenu;
        mPauseScreen.OnResumeGame += ResumeGame;
        mPauseScreen.OnOpenAchievements += OpenAchievements;
        mAchievementsScreen.OnBack += CloseAchievements;

        mDeathScreen.OnReturnToMainMenu += ReturnToMainMenuNoSave;
        mDeathScreen.OnRespawn += RequestRespawn;

        mErrorScreen.OnBackToTitle += LeaveAfterError;
        mErrorScreen.OnQuit += Close;

        mMainMenuScreen.OnTitleQuitGame += Close;
        mMainMenuScreen.OnStartGame += StartGame;
        mMainMenuScreen.OnJoinServer += JoinServerAsync;

        mChatScreen.OnSendMessage += SendChatMessage;
        mConnectingScreen.OnCancel += LeaveServer;
        mDisconnectedScreen.OnBackToMenu += LeaveServer;

        InitAchievements();
    }

    /// <summary>Applies the chosen pack from the main menu: new pixels for every texture, and every cache built from the old ones dropped.
    /// Dropped items, PlayerArm and maps also hold pack pixels, which is why this is only offered with no world loaded.</summary>
    public void ApplyTexturePack(IAssetPack? pack)
    {
        Assets.Use(pack);
        Texture.ReloadAll();
        mRenderer?.ReloadClouds();
        RenderBackend.Current.ForgetAtlasCopies();
        HeldItemRenderer.Clear();
        ArmorModels.Clear();
        mBlockIconRenderer.Rebake();
        FireAnimation.Reset();
        PortalAnimation.Reset();
        ((ItemClock)ItemRegistry.Get(ItemType.Clock)).Reset();
        ((ItemCompass)ItemRegistry.Get(ItemType.Compass)).Reset();
        GameSettings.TexturePack = pack?.Name ?? "";
        GameSettings.Save();
    }

    private static void UseSavedTexturePack()
    {
        if (TexturePacks.Find(GameSettings.TexturePack) is { } saved)
        {
            Assets.Use(saved.Open());
        }
        else
        {
            GameSettings.TexturePack = "";
        }
    }

    #endregion
}
