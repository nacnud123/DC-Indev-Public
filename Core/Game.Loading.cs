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
    private const int LOAD_RADIUS = 2;
    
    private IEnumerator<LoadingScreen.Step>? mLoadSteps;

    /// <summary>The world load as an iterator: each yield hands the loading screen a status and resumes next frame</summary>
    private IEnumerator<LoadingScreen.Step> LoadWorldSteps()
    {
        yield return new("Reading the save", 0.02f);

        var worldData = Serialization.LoadWorldData(Serialization.WorldName)
                        ?? Serialization.CreateWorld(Serialization.WorldName, customSeed: null);

        IsCreative = worldData.IsCreative;
        mWorldSeed = worldData.Seed;
        LoadAchievements(worldData.Achievements);
        Difficulty = (Difficulty)Math.Clamp(worldData.Difficulty, 0, 3);
        this.mTimeOfDay = worldData.WorldTime;

        // Normalize back into [0,1) in case it was saved slightly out of range from float drift
        mTimeOfDay -= MathF.Floor(mTimeOfDay);
        if (mTimeOfDay < 0f)
            mTimeOfDay += 1f;

        // Always Normal; worlds from before the theme and noise options were removed load as Normal too
        mWorldGenSettings = WorldGenSettings.Build((int)WorldTheme.Normal);

        WeatherSystem.LoadState((WeatherState)worldData.WeatherState, worldData.WeatherTicksRemaining);

        mRenderer.ResetCloudOffset();

        mWorld = new World(worldData.Seed, mWorldGenSettings);

        yield return new("Finding a place to stand", 0.05f);

        mSpawnPos = mWorld.FindLandSpawn(radiusChunks: 0);
        mWorld.WorldSpawn = worldData.HasWorldSpawn
            ? new Vector3(worldData.WorldSpawnX, worldData.WorldSpawnY, worldData.WorldSpawnZ)
            : mSpawnPos;

        Vector3 playerPos = worldData.HasPlayerPosition
            ? new Vector3(worldData.PlayerX, worldData.PlayerY, worldData.PlayerZ)
            : mSpawnPos;

        // Ground must be in before the player exists, or they fall through it
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (timer.ElapsedMilliseconds < 30000)
        {
            var (loaded, wanted) = mWorld.PrimeStep(playerPos, LOAD_RADIUS);
            yield return new("Building terrain", 0.1f + 0.75f * loaded / wanted);
            if (loaded == wanted)
                break;
        }

        yield return new("Lighting the world", 0.88f);
        mWorld.FinishPrime();

        yield return new("Spawning", 0.95f);

        mPlayer = new Player(playerPos, mWindow.Size.X / (float)mWindow.Size.Y) { Name = PlayerName };

        mWorld.Players.Clear();
        mWorld.Players.Add(mPlayer);

        mPlayerArm = new PlayerArm(WorldTexture, ItemTexture);

        if (worldData.HasPlayerPosition)
        {
            mPlayer.Camera.SetRotation(worldData.PlayerPitch, worldData.PlayerYaw);
        }

        mInventory = new PlayerInventory();
        mInventory.ItemBroke += OnLocalItemBroke;
        mHotbar = new Hotbar(mBlockIconRenderer, ItemTexture, mInventory);

        if (worldData.PlayerHealth > 0)
            mPlayer.Health = worldData.PlayerHealth;

        if (worldData.Inventory?.Count > 0)
        {
            mInventory.LoadFromSlots(worldData.Inventory);
        }

        mPlayer.SelectedBlock = mHotbar.GetSelectedBlock() ?? BlockType.Grass;
        mPlayer.SelectedMetadata = mHotbar.GetSelectedMetadata();

        BlockEntityManager.LoadAll(Serialization.SaveLocation());
        MapRegistry.LoadAll(Serialization.SaveLocation());

        // Older saves kept only the active dimension's lists, so one saved in the Nether holds the Nether's
        bool oldNetherSave = !worldData.EntitiesPerDimension && worldData.Dimension == (int)Dimension.Nether;
        var overworldPaintings = oldNetherSave ? new List<SavedPainting>() : worldData.Paintings ?? new();
        var overworldEntities = oldNetherSave ? new List<SavedEntity>() : worldData.Entities ?? new();
        var netherPaintings = oldNetherSave ? worldData.Paintings ?? new() : worldData.NetherPaintings ?? new();
        var netherEntities = oldNetherSave ? worldData.Entities ?? new() : worldData.NetherEntities ?? new();

        WorldEntitySerializer.LoadPaintings(overworldPaintings, mWorld);
        WorldEntitySerializer.Load(overworldEntities, mWorld);

        mMobSpawner = new MobSpawner(mWorld, mGameRandom);
        mRenderer.SetSession(mWorld, mPlayer, mTickSystem, mPlayerArm, mHotbar, mHudScreen);

        DimensionManager.Init(mWorld, worldData.Seed);
        DimensionManager.SetSavedNether(netherPaintings, netherEntities);

        // Saved in the Nether: everything above loaded the Overworld, so now move the player into the Nether at their saved position
        if (worldData.HasPlayerPosition && worldData.Dimension == (int)Dimension.Nether)
        {
            yield return new("Entering the Underburn", 0.98f);
            DimensionManager.ResumeInNether(playerPos);
        }
    }
}
