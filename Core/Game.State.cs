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
    #region Game State

    private void StartGame(int volumeSFX, int volumeMusic, bool isCreative = false)
    {
        mWorldGenSettings = WorldGenSettings.Build((int)WorldTheme.Normal);
        IsCreative = isCreative;
        mAudioManager.SfxVol = volumeSFX;
        mAudioManager.MusicVol = volumeMusic;
        mAudioManager.PlayBackgroundMusic();
        mLoadingFrames = 0;
        mLoadSteps = null;
        mLoadingScreen.Begin();
        CurrentState = GameState.Loading;
    }

    private void OnFocusChanged(bool focused)
    {
        if (!focused && CurrentState == GameState.Playing && mWorld != null)
        {
            PauseGame();
        }
    }

    private const float PAUSE_SAVE_MIN_SECONDS = 10f;

    private void PauseGame()
    {
        // mAutosaveTimer counts from the last save of any kind
        if (mNetwork == null && mWorld != null && mAutosaveTimer >= PAUSE_SAVE_MIN_SECONDS)
        {
            SaveWorldToDisk();
        }

        EnterMenuState(GameState.Paused);
    }

    private void ResumeGame()
    {
        CurrentState = GameState.Playing;
        SetCursorGrabbed(true);
    }
    
    private void OpenAchievements() => CurrentState = GameState.Achievements;

    private void CloseAchievements() => CurrentState = GameState.Paused;

    private void EnterMenuState(GameState state)
    {
        CurrentState = state;
        SetCursorGrabbed(false);
        mMouse.Position = new Vector2(mWindow.Size.X / 2f, mWindow.Size.Y / 2f);
    }

    private static bool IsContainerState(GameState state) =>
        state is GameState.Inventory or GameState.Crafting or GameState.Furnace
            or GameState.Chest or GameState.DoubleChest or GameState.Dispenser;

    private IGameScreen? ContainerScreenFor(GameState state) => state switch
    {
        GameState.Inventory => IsCreative ? mCreativeInventoryScreen : mInventoryScreen,
        GameState.Crafting => mCraftingScreen,
        GameState.Furnace => mFurnaceScreen,
        GameState.Chest => mChestScreen,
        GameState.DoubleChest => mDoubleChestScreen,
        GameState.Dispenser => mDispenserScreen,
        _ => null
    };

    private static GameState? ContainerStateFor(BlockType block) => block switch
    {
        BlockType.WorkBench => GameState.Crafting,
        BlockType.Furnace or BlockType.FurnaceLit => GameState.Furnace,
        BlockType.Chest => GameState.Chest,
        BlockType.DoubleChest => GameState.DoubleChest,
        BlockType.Dispenser => GameState.Dispenser,
        _ => null
    };

    public void OpenContainer(BlockType block, Vector3i pos)
    {
        switch (ContainerStateFor(block))
        {
            case GameState.Crafting:
                EnterMenuState(GameState.Crafting);
                break;
            case GameState.Furnace:
                OpenFurnace(pos);
                break;
            case GameState.Chest:
                OpenChest(pos);
                break;
            case GameState.DoubleChest:
                OpenDoubleChest(BlockPlacer.GetDoubleChestCanonical(pos, BlockPlacer.GetDoubleChestNeighbor(mWorld, pos)));
                break;
            case GameState.Dispenser:
                OpenDispenser(pos);
                break;
        }
    }

    public void CloseContainerFor(BlockType block)
    {
        if (ContainerStateFor(block) == CurrentState)
        {
            CloseContainer();
        }
    }

    public void CloseContainer()
    {
        bool wasChest = CurrentState is GameState.Chest or GameState.DoubleChest;
        ContainerScreenFor(CurrentState)?.OnClose();
        ResumeGame();
        if (wasChest)
        {
            PlayChestSound(mOpenChestPos, opening: false);
        }
    }

    private void OpenInventory()
    {
        Unlock(AchievementId.OpenInventory);
        EnterMenuState(GameState.Inventory);
    }

    public void SwitchActiveWorld(World newWorld, Vector3 newPlayerPosition)
    {
        mWorld.Players.Remove(mPlayer);
        mWorld = newWorld;
        BlockEntityManager.SelectDimension(newWorld.IsNether ? 1 : 0);
        mWorld.Players.Add(mPlayer);
        mPlayer.Position = newPlayerPosition;

        mWorldGenSettings = mWorld.Settings;

        mMobSpawner = new MobSpawner(mWorld, mGameRandom);
        mRenderer.SetSession(mWorld, mPlayer, mTickSystem, mPlayerArm, mHotbar, mHudScreen);
    }

    private void OpenFurnace(Vector3i pos)
    {
        mFurnaceScreen.SetFurnace(BlockEntityManager.GetOrCreateFurnace(pos));
        EnterMenuState(GameState.Furnace);
    }

    private void OpenChest(Vector3i pos)
    {
        var chest = BlockEntityManager.GetOrCreateChest(pos);
        DungeonLoot.FillIfNeeded(mWorld, pos, chest);
        mChestScreen.SetContainer(chest);
        EnterMenuState(GameState.Chest);
        PlayChestSound(pos, opening: true);
    }

    private void OpenDoubleChest(Vector3i canonicalPos)
    {
        mDoubleChestScreen.SetContainer(BlockEntityManager.GetOrCreateDoubleChest(canonicalPos));
        EnterMenuState(GameState.DoubleChest);
        PlayChestSound(canonicalPos, opening: true);
    }

    private void OpenDispenser(Vector3i pos)
    {
        mDispenserScreen.SetContainer(BlockEntityManager.GetOrCreateDispenser(pos));
        EnterMenuState(GameState.Dispenser);
    }

    private Vector3i mOpenChestPos;

    private void PlayChestSound(Vector3i pos, bool opening)
    {
        mOpenChestPos = pos;
        if (mNetwork == null)
        {
            PlayEffect(EffectId.ChestSound, pos, opening ? 1 : 0);
        }
    }

    public void OpenSignEdit(Vector3i pos)
    {
        if (mNetwork != null)
            return;

        ShowSignEditor(pos);
    }

    private void ShowSignEditor(Vector3i pos)
    {
        var sign = BlockEntityManager.GetOrCreateSign(pos);
        mSignEditScreen.Open(pos, sign.Lines);
        EnterMenuState(GameState.SignEdit);
    }

    public void CloseSignEdit() => ResumeGame();

    public void StartSleeping(Vector3i bedPos)
    {
        mPlayer!.StartSleeping(mWorld, bedPos);
        EnterBedScreen();
    }

    private void EnterBedScreen() => EnterMenuState(GameState.Sleeping);

    public void ShowTransient(string message, float seconds) => mChatScreen.AddMessage(message);

    /// <summary>Saves modified chunks (unmodified ones regenerate from the seed), plus block entities, the player, entities and paintings</summary>
    private void SaveWorldToDisk()
    {
        // Any save restarts the autosave countdown
        mAutosaveTimer = 0f;

        // Each world saves to its own folder; only loaded chunks, since unloaded ones were saved on the way out
        int savedCount = mWorld.SaveModifiedChunks();
        savedCount += DimensionManager.SaveInactive();
        Console.WriteLine($"Saved {savedCount} modified chunks.");

        BlockEntityManager.SaveAll(Serialization.SaveLocation());
        MapRegistry.SaveAll(Serialization.SaveLocation());

        var saveData = Serialization.LoadWorldData(Serialization.WorldName);
        if (saveData != null)
        {
            saveData.HasPlayerPosition = true;
            saveData.Dimension = (int)DimensionManager.CurrentDimension;
            saveData.IsCreative = IsCreative;
            saveData.Difficulty = (int)Difficulty;
            saveData.Achievements = mAchievements.Save();
            saveData.PlayerX = mPlayer.Position.X;
            saveData.PlayerY = mPlayer.Position.Y;
            saveData.PlayerZ = mPlayer.Position.Z;
            saveData.PlayerYaw = mPlayer.Camera.Yaw;
            saveData.PlayerPitch = mPlayer.Camera.Pitch;
            saveData.HasWorldSpawn = true;
            saveData.WorldSpawnX = mWorld.WorldSpawn.X;
            saveData.WorldSpawnY = mWorld.WorldSpawn.Y;
            saveData.WorldSpawnZ = mWorld.WorldSpawn.Z;
            saveData.LastPlayed = DateTime.Now;
            saveData.WorldTime = mTimeOfDay;
            saveData.WeatherState = (int)WeatherSystem.State;
            saveData.WeatherTicksRemaining = WeatherSystem.TicksRemaining;
            saveData.Inventory = mInventory.SaveToSlots();
            saveData.PlayerHealth = mPlayer.Health;
            (saveData.Paintings, saveData.Entities) = DimensionManager.SaveEntities(Dimension.Overworld);
            (saveData.NetherPaintings, saveData.NetherEntities) = DimensionManager.SaveEntities(Dimension.Nether);
            saveData.EntitiesPerDimension = true;
            Serialization.SaveWorldMetadata(saveData);
        }
        else
        {
            Serialization.UpdateLastPlayed(Serialization.WorldName);
        }
    }

    private void OnLocalItemBroke(ItemStack broken)
    {
        var eye = mPlayer.Camera.Position;
        PlayEffect(EffectId.ItemBreak, new Vector3i((int)MathF.Floor(eye.X), (int)MathF.Floor(eye.Y), (int)MathF.Floor(eye.Z)), (int)broken.Item);
    }

    private void TeardownWorld()
    {
        mRenderer.ClearSession();
        mAchievementToast.Clear();
        BlockEntityManager.Clear();
        MapRegistry.Clear();

        DimensionManager.Reset();

        mWorld?.Dispose();
        mWorld = null!;
        mPlayer = null!;

        CurrentState = GameState.MainMenu;
        SetCursorGrabbed(false);
        mMainMenuScreen.ResetToTitle();

        mAudioManager?.Stop();
    }

    private void ReturnToMainMenu()
    {
        if (IsMultiplayer)
        {
            LeaveServer();
            return;
        }

        // Saving blocks the window, so the screen is shown for a few frames first, as Loading does
        mLoadingScreen.Begin("Saving level");
        mLoadingScreen.Show(new LoadingScreen.Step("Saving chunks", 1f));
        mLoadingFrames = 0;
        CurrentState = GameState.Saving;
    }

    private void ReturnToMainMenuNoSave() => TeardownWorld();

    private void ShowError(Exception error)
    {
        if (CurrentState == GameState.Error)
        {
            Console.WriteLine(error);
            Close();
            return;
        }

        mErrorScreen.Show(error);
        CurrentState = GameState.Error;
        SetCursorGrabbed(false);
    }

    private void LeaveAfterError()
    {
        if (IsMultiplayer)
        {
            LeaveServer();
        }
        else
        {
            TeardownWorld();
        }

        CurrentState = GameState.MainMenu;
    }

    private bool RenderInBedScreen()
    {
        var display = ImGui.GetIO().DisplaySize;
        float sleep = MathF.Min(1f, mPlayer.SleepTicks / (float)Player.SLEEP_TICKS_TO_SKIP);
        ImGui.GetBackgroundDrawList().AddRectFilled(Vector2.Zero, display,
            ImGui.ColorConvertFloat4ToU32(new Vector4(0.06f, 0.06f, 0.12f, sleep * SLEEP_MAX_DARKNESS)));

        ImGui.SetNextWindowPos(new Vector2(display.X * 0.5f, display.Y - 90f), ImGuiCond.Always, new Vector2(0.5f, 0.5f));
        ImGui.Begin("InBed", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
                             ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoBackground);
        bool leave = GuiTextures.Button("Leave Bed", new Vector2(200f, 40f));
        ImGui.End();
        return leave;
    }

    private void LeaveBed()
    {
        mNetwork?.Send(PacketId.EntityAction, w =>
        {
            w.WriteInt(mPlayer.Id);
            w.WriteByte(EntityActionId.LEAVE_BED);
        });
        mPlayer.WakeUp(mWorld);
        ExitBedScreen();
    }

    private void ExitBedScreen()
    {
        CurrentState = GameState.Playing;
        SetCursorGrabbed(true);
        mIsFirstMouse = true;
    }

    private void SkipNight()
    {
        mTimeOfDay = 0f;
        WeatherSystem.ClearStorm();
        mPlayer.WakeUp(mWorld);
    }

    #endregion
}
