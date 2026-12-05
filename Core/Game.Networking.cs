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
    #region Networking

    /// <summary>`async void` is safe here: it's an event handler, and ConnectAsync reports failure as `false` rather than throwing</summary>
    private async void JoinServerAsync(string address)
    {
        mConnectingScreen.ServerAddress = address;
        mConnectingScreen.CurrentPhase = ConnectingScreen.Phase.Connecting;
        CurrentState = GameState.Connecting;

        var network = new ClientNetwork();
        mConnecting = network;
        mIsLoginComplete = false;

        bool ok = await network.ConnectAsync(address, PlayerName);

        // Cancel is on screen throughout the await; if it was used, this result is for a socket nobody wants any more
        if (!ReferenceEquals(mConnecting, network))
        {
            network.Disconnect();
            return;
        }

        if (!ok)
        {
            mDisconnectedScreen.Reason = network.DisconnectReason ?? "Could not connect";
            CurrentState = GameState.Disconnected;
            mConnecting = null;
            return;
        }

        mConnectingScreen.CurrentPhase = ConnectingScreen.Phase.DownloadingTerrain;

        mIsLoginComplete = true;
    }

    /// <summary>Multiplayer version of LoadWorldSteps; main thread only, since PlayerArm and Hotbar create GL objects</summary>
    private void BuildNetworkSession(ClientNetwork network)
    {
        NetworkChunkSource? source = null;
        mNetDimension = network.LocalDimension;
        mWorld = new World(seed: 0, settings: NetworkThemeFor(mNetDimension), w => source = new NetworkChunkSource(w));
        mWorldGenSettings = mWorld.Settings;
        BlockEntityManager.Clear();
        BlockEntityManager.SelectDimension(mNetDimension);
        mChunkSource = source;
        mWorld.Streamer.ChunkIntegrated = OnChunkIntegrated;

        mPlayer = new Player(Vector3.Zero, mWindow.Size.X / (float)mWindow.Size.Y) { Name = PlayerName };
        mPlayer.AssignNetworkId(network.LocalEntityId);
        mWorldSeed = network.Seed;
        LoadMultiplayerAchievements();

        mWorld.Players.Clear();
        mWorld.Players.Add(mPlayer);

        mPlayerArm = new PlayerArm(WorldTexture, ItemTexture);
        mInventory = new PlayerInventory();
        mHotbar = new Hotbar(mBlockIconRenderer, ItemTexture, mInventory);
        mPlayer.SelectedBlock = mHotbar.GetSelectedBlock() ?? BlockType.Grass;
        mPlayer.SelectedMetadata = mHotbar.GetSelectedMetadata();

        // Constructed so the debug spawn key doesn't NRE; its Tick is skipped in multiplayer
        mMobSpawner = new MobSpawner(mWorld, mGameRandom);

        mAudioManager.SfxVol = mMainMenuScreen.SfxVolume;
        mAudioManager.MusicVol = mMainMenuScreen.MusicVolume;
        mAudioManager.PlayBackgroundMusic();

        Entity.PlayStepSoundCallback = mAudioManager.PlayBlockContactSound;

        mChatScreen.Clear();
        mDeferredBlocks.Clear();
        mDeferredBlockCount = 0;
        ClearRemotePlayers();
        HookLocalBlockEdits();
        mPlayer.ServerOwnsHealth = true;
        mWorld.ServerDrivenBlockTicks = true;

        mRenderer.SetSession(mWorld, mPlayer, mTickSystem, mPlayerArm, mHotbar, mHudScreen);
    }

    private int mNetDimension;

    private static WorldGenSettings NetworkThemeFor(int dimension) =>
        WorldGenSettings.Build((int)(dimension == 1 ? WorldTheme.Hell : WorldTheme.Normal));

    private void SwitchNetworkDimension(int dimension)
    {
        // Arriving in a portal, it won't charge until they step out
        mPlayer.OnPortalTravel();

        if (mPlayer.Vehicle != null)
        {
            mPlayer.Dismount();
        }

        mPlayer.ActiveBobber = null;
        var old = mWorld;

        NetworkChunkSource? source = null;
        mWorld = new World(seed: 0, settings: NetworkThemeFor(dimension), w => source = new NetworkChunkSource(w));
        mChunkSource = source;
        mWorld.Streamer.ChunkIntegrated = OnChunkIntegrated;
        mWorld.ServerDrivenBlockTicks = true;
        mWorld.Players.Clear();
        mWorld.Players.Add(mPlayer);

        old.Dispose();

        mNetDimension = dimension;
        mWorldGenSettings = mWorld.Settings;
        mMobSpawner = new MobSpawner(mWorld, mGameRandom);
        mDeferredBlocks.Clear();
        mDeferredBlockCount = 0;
        ClearRemotePlayers();
        BlockEntityManager.Clear();
        BlockEntityManager.SelectDimension(dimension);

        mRenderer.SetSession(mWorld, mPlayer, mTickSystem, mPlayerArm, mHotbar, mHudScreen);

        // The arrival's chunks haven't come yet; wait on the loading screen for the ground rather than fall through it
        mConnectingScreen.CurrentPhase = ConnectingScreen.Phase.DownloadingTerrain;
        CurrentState = GameState.Connecting;
        SetCursorGrabbed(false);
    }

    /// <summary>Draining on the MAIN thread is what lets handlers touch the world without locking</summary>
    private void PumpNetwork()
    {
        if (mNetwork == null)
            return;

        while (mNetwork.Inbox.TryDequeue(out var packet))
        {
            HandleServerPacket(packet);
        }

        // A dropped socket arrives as IsConnected going false, not as a packet, so it must be polled
        if (!mNetwork.IsConnected && CurrentState is GameState.Playing or GameState.Connecting)
        {
            mDisconnectedScreen.Reason = mNetwork.DisconnectReason ?? "Connection lost";
            CurrentState = GameState.Disconnected;
            mNetwork = null;
        }
    }

    /// <summary>Stage 5 handles almost nothing; later stages add cases here (chunks 6, entities 7, chat 8)</summary>
    private void HandleServerPacket(Packet packet)
    {
        var r = packet.OpenBody();

        switch (packet.Id)
        {
            case PacketId.KeepAlive:
                mNetwork!.Send(PacketId.KeepAlive, _ => { }); // echoed straight back
                break;

            case PacketId.DisconnectKick:
                mDisconnectedScreen.Reason = r.ReadString();
                CurrentState = GameState.Disconnected;
                mNetwork = null;
                break;

            // Only the unload case matters; a chunk's arrival is implied by the MapChunk that follows
            case PacketId.PreChunk:
            {
                int chunkX = r.ReadInt();
                int chunkZ = r.ReadInt();
                if (!r.ReadBool())
                {
                    mChunkSource?.OnChunkUnload(chunkX, chunkZ);
                }
                break;
            }

            case PacketId.MapChunk:
            {
                int blockX = r.ReadInt();
                r.ReadShort(); // y, always 0 since whole columns are sent
                int blockZ = r.ReadInt();
                r.ReadByte();
                r.ReadByte();
                r.ReadByte(); // size minus 1 fields, fixed here
                var blob = r.ReadBytes(r.ReadInt());

                // >> 4 not / 16: the shift floors toward negative infinity, which negative chunk coordinates need
                mChunkSource?.OnMapChunk(blockX >> 4, blockZ >> 4, blob);
                break;
            }

            // Sent once during login. Without it the player sits at (0,0,0), inside the ground.
            case PacketId.PlayerPositionLook:
            {
                float x = (float)r.ReadDouble();
                r.ReadDouble(); // stance (eye height)
                float y = (float)r.ReadDouble();
                float z = (float)r.ReadDouble();
                float yaw = r.ReadFloat();
                float pitch = r.ReadFloat();

                var arrivedAt = new Vector3(x, y, z);

                // After a long jump (portal, /tp) wait on the loading screen until the ground arrives, rather than falling through
                bool longJump = CurrentState == GameState.Playing
                                && Vector3.DistanceSquared(mPlayer.Position, arrivedAt) > 48f * 48f;

                mPlayer.Position = arrivedAt;
                mPlayer.Velocity = Vector3.Zero;
                mPlayer.Camera.SetRotation(pitch, yaw);

                if (longJump)
                {
                    mConnectingScreen.CurrentPhase = ConnectingScreen.Phase.DownloadingTerrain;
                    CurrentState = GameState.Connecting;
                    SetCursorGrabbed(false);
                }
                break;
            }

            case PacketId.NamedEntitySpawn: OnNamedEntitySpawn(r); break;
            case PacketId.EntityTeleport: OnEntityTeleport(r); break;
            case PacketId.EntityRelativeMove: OnEntityRelativeMove(r, withLook: false); break;
            case PacketId.EntityLookRelMove: OnEntityRelativeMove(r, withLook: true); break;
            case PacketId.EntityLook: OnEntityLook(r); break;
            case PacketId.DestroyEntity: OnDestroyEntity(r); break;
            case PacketId.Animation: OnEntityAnimation(r); break;
            case PacketId.EntityEquipment: OnEntityEquipment(r); break;
            case PacketId.ChatMessage: OnChatMessage(r); break;
            case PacketId.OpenWindow: OnOpenWindow(r); break;
            case PacketId.WindowItems: OnWindowItems(r); break;
            case PacketId.SetSlot: OnSetSlot(r); break;
            case PacketId.UpdateProgressBar: OnProgressBar(r); break;
            case PacketId.BlockChange: OnBlockChange(r); break;
            case PacketId.MultiBlockChange: OnMultiBlockChange(r); break;
            case PacketId.TimeUpdate: OnTimeUpdate(r); break;
            case PacketId.SoundEffect: OnSoundEffect(r); break;
            case PacketId.UpdateHealth: OnUpdateHealth(r); break;
            case PacketId.Respawn: OnRespawn(r); break;
            case PacketId.EntityVelocity: OnEntityVelocity(r); break;
            case PacketId.MobSpawn: OnMobSpawn(r); break;
            case PacketId.AddObject: OnAddObject(r); break;
            case PacketId.EntityPainting: OnEntityPainting(r); break;
            case PacketId.EntityMetadata: OnEntityMetadata(r); break;
            case PacketId.EntityAction: OnEntityAction(r); break;
            case PacketId.UpdateSign: OnUpdateSign(r); break;
            case PacketId.OpenSignEditor: OnOpenSignEditor(r); break;
            case PacketId.AttachEntity: OnAttachEntity(r); break;
            case PacketId.GameState: OnGameState(r); break;
            case PacketId.PickupSpawn: OnPickupSpawn(r); break;
            case PacketId.CollectItem: OnCollectItem(r); break;

            // Safe to ignore: PacketLayout already consumed the packet's bytes, so the stream stays aligned
            default:
                break;
        }
    }

    private void PumpArrivingChunks()
    {
        // Login finished on the connect thread; the session gets built here, where GL works
        if (mIsLoginComplete && mConnecting is { } ready)
        {
            mIsLoginComplete = false;
            mConnecting = null;

            BuildNetworkSession(ready);
            mNetwork = ready;
        }

        if (mWorld == null || mPlayer == null)
            return;

        mWorld.TickStreaming(mPlayer.Position);
        mWorld.Update(mPlayer.Position);

        var here = ChunkMath.ToChunkCoord(mPlayer.Position);
        if (mWorld.Streamer.GetChunk(here.X, here.Z) != null)
        {
            CurrentState = GameState.Playing;
            SetCursorGrabbed(true);
        }
    }

    private void LeaveServer()
    {
        // Both, because Cancel can land while a connect is still in flight
        mConnecting?.Disconnect();
        mNetwork?.Disconnect();
        mConnecting = null;
        mNetwork = null;
        mIsLoginComplete = false;
        mChunkSource = null;

        TeardownWorld();
    }

    #endregion
}
