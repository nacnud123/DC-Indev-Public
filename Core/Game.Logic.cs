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
using DCI.Terrain.Blocks;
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
    #region Update

    private void OnUpdateFrame(double deltaTime)
    {
        long diagStart = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            OnUpdateFrameInner(deltaTime);
        }
        catch (Exception e)
        {
            ShowError(e);
        }

        RenderDiag.NoteUpdate(mDiagTicks, (System.Diagnostics.Stopwatch.GetTimestamp() - diagStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
        mDiagTicks = 0;
    }

    private int mDiagTicks;

    private void OnUpdateFrameInner(double deltaTime)
    {
        float dt = (float)deltaTime;
        using (AllocProbe.Measure("imguiUpdate"))
        {
            mImGuiController.Update(dt, mMouse, mKeyboard);
        }

        // Outside the switch, so the music gap keeps counting down while paused or in a menu
        mAudioManager.TickMusic(dt);
        // The settings value directly, since the in world volume sync doesn't run on the menu
        mAudioManager.TickMenuMusic(CurrentState == GameState.MainMenu, GameSettings.MusicVolume);

        // Before the switch, so a kick changes CurrentState before this frame picks what to draw
        if (CurrentState != GameState.Error)
        {
            PumpNetwork();
        }

        if (mWorld != null && mPlayer != null && CurrentState != GameState.Error)
        {
            ((ItemClock)ItemRegistry.Get(ItemType.Clock)).Tick();
            ((ItemCompass)ItemRegistry.Get(ItemType.Compass)).Tick();
        }

        switch (CurrentState)
        {
            case GameState.MainMenu:
                mMainMenuScreen?.Render();
                break;

            case GameState.Loading:
                mLoadingScreen.Render(dt);
                mLoadingFrames++;

                // A few frames first so the screen is up before the first slow step
                if (mLoadingFrames < 3)
                    break;

                mLoadSteps ??= LoadWorldSteps();
                if (mLoadSteps.MoveNext())
                {
                    mLoadingScreen.Show(mLoadSteps.Current);
                    break;
                }

                mLoadSteps = null;
                CurrentState = GameState.Playing;
                SetCursorGrabbed(true);
                break;

            case GameState.Error:
                mErrorScreen.Render();
                break;

            case GameState.Saving:
                mLoadingScreen.Render(dt);
                if (++mLoadingFrames < 3)
                    break;

                SaveWorldToDisk();
                TeardownWorld();
                break;

            case GameState.Paused:
                if (IsKeyPressed(SilkKey.Escape))
                {
                    if (mPauseScreen?.TryCloseOptions() != true)
                    {
                        ResumeGame();
                    }

                    break;
                }

                // On a server the world keeps going regardless of this client's menu, so keep simulating or everything snaps on resume
                if (mNetwork != null && !TickWorld(dt)) break;

                mPauseScreen?.Render();
                break;
            
            case GameState.Achievements:
                if (IsKeyPressed(SilkKey.Escape))
                {
                    CloseAchievements();
                    break;
                }

                if (mNetwork != null && !TickWorld(dt)) break;

                mAchievementsScreen.Render(mAchievements);
                break;

            case GameState.Died:
                mDeathScreen?.Render();
                break;

            case GameState.Connecting:
                PumpArrivingChunks();
                mConnectingScreen?.Render();
                break;

            case GameState.Disconnected:
                mDisconnectedScreen?.Render();
                break;

            case GameState.Inventory or GameState.Crafting or GameState.Furnace
                or GameState.Chest or GameState.DoubleChest or GameState.Dispenser:
                if (IsKeyPressed(SilkKey.Escape) || IsKeyPressed(Keybindings.Inventory))
                {
                    CloseContainer();
                    RenderClosingFrameHud();
                    break;
                }

                var containerScreen = ContainerScreenFor(CurrentState);
                bool showHotbar = CurrentState != GameState.Inventory;
                if (!TickWorld(dt)) break;
                containerScreen?.Render();
                if (showHotbar)
                {
                    mHotbar?.Render();
                }
                break;

            case GameState.SignEdit:
                // The sign edit screen closes itself, so this polls IsOpen instead of checking Escape
                if (!TickWorld(dt)) break;
                mSignEditScreen?.Render();
                if (mSignEditScreen is { IsOpen: false })
                {
                    CloseSignEdit();
                }
                break;

            case GameState.Sleeping:
                // Connected, the server skips the night and sends WOKEN
                if (!TickWorld(dt)) break;

                if (mNetwork == null && mPlayer.IsFullyAsleep)
                {
                    SkipNight();
                }

                if (!mPlayer.IsSleeping)
                {
                    ExitBedScreen();
                    break;
                }

                RenderMultiplayerOverlays(dt);
                if (!mRenderer.HideUi)
                {
                    mHotbar?.Render();
                }
                mRenderer.RenderHudOverlay();

                if (IsKeyPressed(Keybindings.ThirdPerson))
                {
                    CycleCameraView();
                    mPlayer.AimSleepingCamera();
                }

                if (RenderInBedScreen() || IsKeyPressed(SilkKey.Escape))
                {
                    LeaveBed();
                }
                break;

            case GameState.Playing:
                // Chat takes the keyboard first: Escape must close it rather than pause, and typing "s" must not walk you backwards
                if (mChatScreen.IsOpen)
                {
                    if (!TickWorld(dt)) break;

                    RenderMultiplayerOverlays(dt);
                    mHotbar?.Render();
                    mRenderer.RenderHudOverlay();
                    RenderDebugOverlayIfEnabled();
                    break;
                }

                if (IsKeyPressed(SilkKey.Escape))
                {
                    PauseGame();
                    break;
                }

                if (IsKeyPressed(Keybindings.Inventory))
                {
                    OpenInventory();
                    break;
                }

                if (IsKeyPressed(Keybindings.ThirdPerson))
                {
                    CycleCameraView();
                }

                if (mNetwork != null)
                {
                    if (IsKeyPressed(SilkKey.T))
                    {
                        mChatScreen.Open(withSlash: false);
                    }
                    if (IsKeyPressed(SilkKey.Slash))
                    {
                        mChatScreen.Open(withSlash: true);
                    }
                }

                ProcessInput(dt);
                if (!TickWorld(dt)) break;

                RenderMultiplayerOverlays(dt);
                if (!mRenderer.HideUi)
                {
                    mHotbar?.Render();
                    RenderDebugOverlayIfEnabled();
                }
                mRenderer.RenderHudOverlay();
                break;
        }

        bool inWorld = CurrentState is not (GameState.MainMenu or GameState.Loading or GameState.Connecting
            or GameState.Saving or GameState.Error);
        mAchievementToast.Render(dt, visible: inWorld && !mRenderer.HideUi);

        mPressedThisFrame.Clear();
        mMouseButtonsPressed.Clear();
        mWasInputSampledThisFrame = false;
    }

    private bool TickWorld(float dt)
    {
        UpdateGameLogic(dt);
        return CurrentState != GameState.Died;
    }

    private void RenderClosingFrameHud()
    {
        if (!mRenderer.HideUi)
        {
            mHotbar?.Render();
        }
        mRenderer.RenderHudOverlay();
    }

    private void CycleCameraView()
    {
        var cam = mPlayer.Camera;
        (cam.IsThirdPerson, cam.IsFrontView) = (cam.IsThirdPerson, cam.IsFrontView) switch
        {
            (false, _) => (true, false),
            (true, false) => (true, true),
            _ => (false, false),
        };
    }

    private void ProcessInput(float dt)
    {
        mPlayer.SelectedBlock = mHotbar?.GetSelectedBlock() ?? BlockType.Air;
        mPlayer.SelectedMetadata = mHotbar?.GetSelectedMetadata() ?? 0;

        HandleToggleKeys();
        if (mNetwork == null)
        {
            HandleResetKey();
        }

        HandleMouseLook();
        HandleHotbarKeys();
        // Holding Ctrl throws the whole stack
        if (IsKeyPressed(Keybindings.DropItem))
        {
            DropHeldItem(wholeStack: IsKeyDown(SilkKey.ControlLeft) || IsKeyDown(SilkKey.ControlRight));
        }

        if (IsMouseButtonPressed(SilkMouseButton.Middle) && mIsCursorGrabbed)
        {
            PickBlock();
        }

        // Player consumes intent rather than reading the keyboard, so the same movement code can be driven by packets on a server
        AccumulatePlayerInput();

        mPlayerArm?.Update(dt, mPlayer.HorizontalSpeed);

        if (mPlaceCooldown > 0f) mPlaceCooldown -= dt;
        if (mSwingCooldown > 0f) mSwingCooldown -= dt;

        HandleAttack(dt);
        HandleUse();
    }

    /// <summary>Wireframe, cursor, hide UI, screenshots, overlay and render distance</summary>
    private void HandleToggleKeys()
    {
        if (IsKeyPressed(Keybindings.Wireframe))
        {
            mIsWireframeMode = !mIsWireframeMode;
            // TODO: ImGuiController resets PolygonMode to Fill every frame, stomping this toggle almost immediately
            GlContext.Gl.PolygonMode(TriangleFace.FrontAndBack, mIsWireframeMode ? PolygonMode.Line : PolygonMode.Fill);
        }

        if (IsKeyPressed(Keybindings.ToggleCursor))
        {
            mIsCursorGrabbed = !mIsCursorGrabbed;
            SetCursorGrabbed(mIsCursorGrabbed);
            mIsFirstMouse = true;
        }

        if (IsKeyPressed(Keybindings.HideUi))
            mRenderer.HideUi = !mRenderer.HideUi;

        if (IsKeyPressed(Keybindings.CameraScreenshot))
            mIsScreenshotRequested = true;

        if (IsKeyPressed(Keybindings.IsometricMap))
        {
            TakeIsometricMap();
        }

        if (IsKeyPressed(SilkKey.F3))
            mShowDebugOverlay = !mShowDebugOverlay;

        if (IsKeyPressed(Keybindings.RenderDistUp))
            GameSettings.RenderDistance = Math.Min(GameSettings.RenderDistance * 2, 256);

        if (IsKeyPressed(Keybindings.RenderDistDown))
            GameSettings.RenderDistance = Math.Max(GameSettings.RenderDistance / 2, 32);
    }

    private Vector3i? LookedAtBlock()
    {
        var hit = mWorld.Raycast(mPlayer.Camera.Position, mPlayer.Camera.Front);
        return hit.Type == RaycastHitType.Block ? hit.BlockPos : null;
    }

    private Vector3 RespawnTarget()
    {
        if (DimensionManager.CurrentDimension == Dimension.Overworld && mPlayer.SpawnPoint != default)
        {
            var bed = mPlayer.SpawnPoint;
            mWorld.PrimeAround(new Vector3(bed.X, bed.Y, bed.Z), radiusChunks: 1);
            if (mPlayer.BedRespawnPosition(mWorld) is { } spot)
                return spot;
        }

        mWorld.PrimeAround(mPlayer.WorldSpawn, radiusChunks: 1);
        return mPlayer.WorldSpawn;
    }

    private void HandleResetKey()
    {
        if (IsKeyPressed(Keybindings.ResetPosition))
        {
            mPlayer.ResetPosition(RespawnTarget());
        }
    }

    private void HandleMouseLook()
    {
        if (!mIsCursorGrabbed)
            return;

        // First frame after grabbing the cursor: snap instead of diffing, to avoid a huge look jump
        if (mIsFirstMouse)
        {
            mLastMousePos = mMousePosition;
            mIsFirstMouse = false;
        }

        var delta = mMousePosition - mLastMousePos;
        mPlayer.HandleMouseLook(new Vector2(delta.X, delta.Y));
        mLastMousePos = mMousePosition;
    }

    private static readonly SilkKey[] HotbarKeys =
    [
        SilkKey.Number1, SilkKey.Number2, SilkKey.Number3, SilkKey.Number4, SilkKey.Number5,
        SilkKey.Number6, SilkKey.Number7, SilkKey.Number8, SilkKey.Number9, SilkKey.Number0,
    ];

    private void HandleHotbarKeys()
    {
        for (int i = 0; i < HotbarKeys.Length; i++)
        {
            if (IsKeyPressed(HotbarKeys[i]))
            {
                SelectHotbarSlot(i);
            }
        }
    }

    private void DropHeldItem(bool wholeStack)
    {
        if (mNetwork != null)
        {
            SendDropHeld(wholeStack);
            return;
        }

        if (mHotbar.GetSelectedStack() is not { } selected)
            return;

        int slot = PlayerInventory.HOTBAR_START + mHotbar.SelectedSlotIndex;
        int count = wholeStack ? selected.Count : 1;

        if (wholeStack)
        {
            mInventory.SetSlot(slot, null);
        }
        else
        {
            mInventory.ConsumeOne(slot);
        }
        if (!mHotbar.GetSelectedStack().HasValue)
        {
            mPlayer.SelectedBlock = BlockType.Air;
            mPlayer.SelectedMetadata = 0;
        }

        var drop = new DroppedItemEntity(mPlayer.Camera.Position + mPlayer.Camera.Front * 0.5f, selected.WithCount(count))
        {
            Velocity = mPlayer.Camera.Front * 5f + new Vector3(0f, 2f, 0f),
            PickupDelay = DroppedItemEntity.THROWN_PICKUP_DELAY,
        };
        mWorld.AddEntity(drop);
    }

    /// <summary>Middle click: selects the looked at block in the hotbar, swapping it in from the inventory if needed; creative just hands you one</summary>
    private void PickBlock()
    {
        var hit = mWorld.Raycast(mPlayer.Camera.Position, mPlayer.Camera.Front);
        if (hit.Type != RaycastHitType.Block || hit.BlockType == BlockType.Air)
            return;

        var pos = hit.BlockPos;
        byte meta = BlockRegistry.Get(hit.BlockType).ItemMetadata((byte)mWorld.GetMetadata(pos.X, pos.Y, pos.Z));
        bool Matches(ItemStack? s) => s is { IsBlock: true } b && b.Block == hit.BlockType && b.Metadata == meta;

        for (int i = 0; i < PlayerInventory.HOTBAR_SLOTS; i++)
        {
            if (Matches(mInventory.GetSlot(PlayerInventory.HOTBAR_START + i)))
            {
                mHotbar.SetHotbarSlot(i);
                return;
            }
        }

        if (IsCreative)
        {
            mHotbar.SetBlockInCurrentSlot(hit.BlockType, meta);
            return;
        }

        int held = PlayerInventory.HOTBAR_START + mHotbar.SelectedSlotIndex;
        for (int i = 0; i < PlayerInventory.MAIN_SLOTS; i++)
        {
            if (!Matches(mInventory.GetSlot(i)))
                continue;

            // A server owns the inventory, so ask it for the same swap a number key does
            if (mNetwork != null)
            {
                Windows.SendHotbarSwap(WindowLayout.FromInventoryIndex(WindowKind.PlayerInventory, i), mHotbar.SelectedSlotIndex, mNetwork);
                return;
            }

            var found = mInventory.GetSlot(i);
            mInventory.SetSlot(i, mInventory.GetSlot(held));
            mInventory.SetSlot(held, found);
            return;
        }
    }

    private void HandleAttack(float dt)
    {
        bool holdingAttack = IsMouseButtonDown(SilkMouseButton.Left) && mIsCursorGrabbed;
        if (!holdingAttack)
        {
            mHasHitEntity = false;
        }

        // Holding attack after hitting an entity must not go on to break the block behind it
        mPlayer.UpdateBreaking(mWorld, dt, holdingAttack && !mHasHitEntity);

        if (holdingAttack && mSwingCooldown <= 0f)
        {
            mPlayerArm?.TriggerSwing();
            SendSwing();
            mSwingCooldown = SWING_INTERVAL;
        }
        else if (!holdingAttack)
        {
            mSwingCooldown = 0f;
        }

        if (!IsMouseButtonPressed(SilkMouseButton.Left))
            return;

        var hit = mWorld.Raycast(mPlayer.Camera.Position, mPlayer.Camera.Front);
        if (hit.Type != RaycastHitType.Entity)
            return;

        mHasHitEntity = true;

        // On a server the hit is a request: it checks reach and works out damage from the held slot itself
        if (mNetwork != null)
        {
            SendAttack(hit.Entity!.Id);
            return;
        }

        var held = mHotbar?.GetSelectedStack();
        int damage = held is { IsBlock: false } heldItem ? ItemRegistry.Get(heldItem.Item).AttackDamage : BARE_HAND_DAMAGE;
        hit.Entity!.AttackFrom(mPlayer.Position, damage, mPlayer);
    }

    /// <summary>Right mouse: holding it places a run of blocks, one on press, then one every 4 ticks</summary>
    private void HandleUse()
    {
        bool usePressed = IsMouseButtonPressed(SilkMouseButton.Right);
        bool useHeld = IsMouseButtonDown(SilkMouseButton.Right) && mIsCursorGrabbed;

        if (!useHeld)
            mPlaceCooldown = 0f;

        if (!usePressed && !(useHeld && mPlaceCooldown <= 0f))
            return;

        if (mPlayer.Vehicle == null)
        {
            var hit = mWorld.Raycast(mPlayer.Camera.Position, mPlayer.Camera.Front);
            if (hit.Type == RaycastHitType.Entity && TryUseEntity(hit.Entity!))
            {
                mPlaceCooldown = PLACE_INTERVAL;
                return;
            }
        }

        mPlaceCooldown = PLACE_INTERVAL;
        mPlayerArm?.TriggerSwing();
        SendSwing();
        var selected = mHotbar.GetSelectedStack();
        bool blockUsed = mPlayer.HandleBlockInteraction(mWorld, false, true);

        if (selected is not { IsBlock: false })
            return;

        // A furnace, chest or lever that took the click keeps the held food or bucket from being used too.
        // Connected, the block click was a placement packet the server resolves the same way, so the use packet still goes
        if (blockUsed && mNetwork == null)
            return;

        // Buckets, food, bows and paintings change state the server owns; running them locally would use the item twice
        if (mNetwork != null)
        {
            SendUseItem();
        }
        else
        {
            mPlayer.UseHeldItem(mWorld, selected.Value.Item);
        }
    }

    /// <summary>Board it, use a cart, or interact with a mob; false leaves the click to the block behind</summary>
    private bool TryUseEntity(Entity entity)
    {
        if (entity is { Rider: null } and (BoatEntity or MinecartEntity { Kind: MinecartEntity.CartKind.Empty } or Pig { IsSaddled: true }))
        {
            mPlayer.StartRiding(entity);
            if (mNetwork != null)
            {
                // The client runs the vehicle while riding it, so it stops being a proxy; the server can refuse by detaching us
                entity.IsRemoteProxy = false;
                SendAttach(entity.Id);
            }

            return true;
        }

        if (entity is MinecartEntity { Kind: not MinecartEntity.CartKind.Empty } cart)
        {
            if (mNetwork != null)
            {
                SendInteract(cart.Id);
            }
            else
            {
                UseCart(cart, mPlayer);
            }
            return true;
        }

        if (mNetwork != null)
        {
            bool forServer = entity is { IsRemoteProxy: true } and not RemotePlayerEntity
                             && (entity is Wolf || mHotbar.GetSelectedStack() is { IsBlock: false } held
                                 && ItemRegistry.Get(held.Item) is ItemDye or ItemBoneMeal or ItemShears or ItemBucketEmpty or ItemSaddle);
            if (!forServer)
                return false;

            mPlayerArm?.TriggerSwing();
            SendInteract(entity.Id);
            return true;
        }

        if (!mPlayer.TryUseHeldItemOnEntity(mWorld, entity) && !entity.OnInteract(mPlayer))
            return false;

        mPlayerArm?.TriggerSwing();
        return true;
    }

    private void SendInteract(int entityId) =>
        mNetwork?.Send(PacketId.UseEntity, w =>
        {
            w.WriteInt(mNetwork.LocalEntityId);
            w.WriteInt(entityId);
            w.WriteByte(0);
        });

    private void TakeIsometricMap()
    {
        if (mWorld == null || mPlayer == null)
            return;

        string path = Screenshots.NextPath("map");
        ShowTransient($"Rendering isometric map to {path}...", 3f);
        mRenderer.CaptureIsometricMap(path, mWorldGenSettings, mWindow.FramebufferSize.X, mWindow.FramebufferSize.Y);
    }

    private void SelectHotbarSlot(int slot)
    {
        mHotbar.SetHotbarSlot(slot);
        var block = mHotbar.GetSelectedBlock();
        if (block.HasValue)
        {
            mPlayer.SelectedBlock = block.Value;
            mPlayer.SelectedMetadata = mHotbar.GetSelectedMetadata();
        }
    }

    /// <summary>Runs day and night plus every 20Hz tick that built up since the last frame</summary>
    private void UpdateGameLogic(float dt)
    {
        ApplySettings();
        TickRideDistance();
        Entity.ListenerPosition = mPlayer.Position;
        mAudioManager.ListenerPosition = mPlayer.Position;
        mAudioManager.ListenerRight = mPlayer.Camera.Right;
        mAudioManager.UpdatePositionedSounds();
        Entity.SfxVol = mAudioManager.SfxVol;

        if (!mWasInputSampledThisFrame)
            mPendingInput = default;

        // Advances with real time so it stays smooth; TimeUpdate packets every 5 s only correct drift
        mTimeOfDay += dt / DAY_LENGTH;
        if (mTimeOfDay >= 1f)
            mTimeOfDay -= 1f;

        // A server saves its own world
        if (mNetwork == null && (mAutosaveTimer += dt) >= AUTOSAVE_SECONDS)
        {
            SaveWorldToDisk();
        }

        // Fixed 20Hz loop; order matters (entities before mob spawning, streaming before scheduled/random ticks, furnace last)
        int ticks = mTickSystem.Accumulate(dt);
        mDiagTicks += ticks;
        for (int i = 0; i < ticks; i++)
        {
            mTickCount++;
            mGameTicks++;

            // Player physics constants are per tick, so the player only ticks at 20 Hz
            mPlayer.Input = mPendingInput;
            mPlayer.Tick(mWorld);

            if (mHotbar.GetSelectedStack() is { IsBlock: false, Item: ItemType.Map } mapStack)
            {
                if (mapStack.ExtraData == 0)
                {
                    int id = MapRegistry.CreateNew((int)mPlayer.Position.X, (int)mPlayer.Position.Z, ItemMap.DimensionOf(mWorld));
                    mapStack = ItemStack.FromItem(ItemType.Map, mapStack.Count, id);
                    mInventory.SetSlot(PlayerInventory.HOTBAR_START + mHotbar.SelectedSlotIndex, mapStack);
                }

                ((ItemMap)ItemRegistry.Get(ItemType.Map)).TickWhileHeld(mapStack, mWorld, mPlayer.Position);
            }

            // The latched edges have been consumed; clear them so one press is one jump
            mPendingInput.IsJumpPressed = false;
            mPendingInput.IsTogglingFly = false;

            using (AllocProbe.Measure("tickEntities"))
            {
                mWorld.TickEntities();
            }

            bool portalFull = mPlayer.TickPortal(out bool portalStarted);
            if (portalStarted)
            {
                PlayPortalSound("portal_trigger", AudioManager.SfxVol);
            }
            if (portalFull && mNetwork == null)
            {
                mPlayer.OnPortalTravel();
                mIsPortalTripPending = true;
            }
            
            mWorld.TickCaveSound(mPlayer.Position);

            // The server owns spawning; running this too would fill the world with mobs only this client can see
            if (mNetwork == null)
            {
                using (AllocProbe.Measure("mobSpawner"))
                {
                    mMobSpawner.Tick();
                }
                WeatherSystem.Tick(mWorld);
            }

            using (AllocProbe.Measure("streaming"))
            {
                mWorld.TickStreaming(mPlayer.Position);
            }
            SendLocalPosition();
            SendHeldSlotIfChanged();
            SendSneakIfChanged();
            mWorld.RandomDisplayUpdates(mPlayer.Position);

            if (mNetwork == null)
            {
                using (AllocProbe.Measure("blockTicks"))
                {
                    mWorld.DoScheduledTick();
                    mWorld.DoRandomTick();
                }
            }

            mRenderer.TickClouds();
            PortalAnimation.Tick();
            
            FireAnimation.Tick();

            if (mNetwork == null)
            {
                BlockEntityManager.TickFurnaces();
            }
        }

        mWorld.Update(mPlayer.Position);

        // Taken here, after the tick loop, since it swaps the world
        if (mIsPortalTripPending)
        {
            mIsPortalTripPending = false;
            PlayPortalSound("portal_travel", AudioManager.SfxVol);
            DimensionManager.TravelThroughPortal();
        }

        // Camera placement/view bob/FOV kick interpolate between the last two ticks, letting a 20 Hz simulation look smooth at high fps
        mPlayer.UpdateVisual(dt, mTickSystem.GetPartialTick());

        using (AllocProbe.Measure("particles"))
        {
            ParticleSystem.Update(dt, mWorld);
        }
        ParticleSystem.UpdateSmoke(dt, mWorld);

        if (mPlayer.Health <= 0 && CurrentState != GameState.Died)
        {
            if (mNetwork == null)
            {
                DropInventoryOnDeath();
            }

            CurrentState = GameState.Died;
            SetCursorGrabbed(false);
        }
    }

    private void UseCart(MinecartEntity cart, Player by)
    {
        if (cart.Kind == MinecartEntity.CartKind.Storage && cart.Cargo != null)
        {
            BlockEntityManager.RegisterChest(cart.CargoKey, cart.Cargo);
            OpenChest(cart.CargoKey);
            return;
        }

        if (cart.Kind == MinecartEntity.CartKind.Powered &&
            mHotbar.GetSelectedStack() is { IsBlock: false, Item: ItemType.Coal } && cart.TryFuel(by))
        {
            mInventory.ConsumeOne(PlayerInventory.HOTBAR_START + mHotbar.SelectedSlotIndex);
        }
    }

    #endregion
}
