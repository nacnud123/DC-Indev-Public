using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using DCI.BlockEntities;
using DCI.Core;
using DCI.Net;
using DCI.Saving;
using DCI.Terrain;
using DCI.Terrain.Infinite;

namespace DCI.Server;

public sealed partial class DCIServer
{
    public bool IsRunning { get; private set; } = true;

    private readonly ServerProperties mProps;
    private readonly TickSystem mTicks = new();
    private readonly List<ServerPlayer> mPlayers = new();
    private readonly ConcurrentQueue<ServerConnection> mPending = new();
    private readonly ConcurrentQueue<string> mConsoleCommands = new();

    private readonly ServerDimension[] mDims = new ServerDimension[2];
    private ServerDimension mActive = null!;
    private World ActiveWorld => mActive.World;
    private ServerGameContext mContext = null!;
    private TcpListener mListener = null!;
    private long mLastTimestamp;
    private int mTicksSinceSave;

    private readonly ILogSink mLog;
    private Thread? mTickThread;

    public DCIServer(ServerProperties props, ILogSink? log = null)
    {
        mProps = props;
        mLog = log ?? new ConsoleLogSink();
    }

    public bool WaitForShutdown(TimeSpan timeout) => mTickThread?.Join(timeout) ?? true;

    public float TimeOfDay => mWorldTime % 24000 / 24000f;

    public bool IsCreative { get; set; }

    public Difficulty Difficulty => mProps.Difficulty;

    public void Start()
    {
        // Bound before the world, since LightingEngine reads GameContext.Current in its constructor
        mContext = new ServerGameContext(this, WorldGenSettings.Build(0));
        GameContext.Bind(mContext);
        GameEntity.FallingBlockEntity.DefaultOnSpawned = RegisterFallingBlock;

        LoadOrCreateWorlds();

        foreach (var dim in mDims)
        {
            dim.World.BeginJournalling();
        }

        Activate(mDims[0]);

        mListener = new TcpListener(IPAddress.Any, mProps.ServerPort);
        mListener.Start();

        _ = Task.Run(AcceptLoopAsync);

        // A foreground thread, so a save isn't cut off when Main returns; the window's Closing handler waits on it
        mTickThread = new Thread(TickLoop) { IsBackground = false, Name = "ServerTick" };
        mTickThread.Start();
    }

    private const int MAX_PENDING = 32;

    private async Task AcceptLoopAsync()
    {
        while (IsRunning)
        {
            TcpClient tcp;
            try
            {
                tcp = await mListener.AcceptTcpClientAsync();
            }
            catch (Exception e)
            {
                if (!IsRunning) return;
                mLog.Log(LogLevel.Warning, $"Accept failed: {e.Message}");
                continue;
            }

            tcp.NoDelay = true;
            var conn = new ServerConnection(tcp);

            if (mPending.Count >= MAX_PENDING)
            {
                conn.Kick("Server is busy, try again");
                continue;
            }

            conn.Start();
            mPending.Enqueue(conn);
        }
    }

    private void TickLoop()
    {
        mLastTimestamp = Stopwatch.GetTimestamp();
        while (IsRunning)
        {
            int due = mTicks.Accumulate(MeasureDelta());
            for (int i = 0; i < due; i++)
            {
                try
                {
                    Tick();
                }
                catch (Exception e)
                {
                    mLog.Log(LogLevel.Error, $"Exception in server tick: {e}");
                }
            }

            Thread.Sleep(1);
        }
    }

    private void Tick()
    {
        Activate(mDims[0]);
        AcceptPendingLogins();
        foreach (var p in mPlayers.ToList())
        {
            Activate(DimOf(p));
            DrainInbox(p);
        }

        Activate(mDims[0]);
        while (mConsoleCommands.TryDequeue(out var cmd))
        {
            RunConsoleCommand(cmd);
        }

        foreach (var dim in mDims)
        {
            if (!IsOccupied(dim))
                continue;

            Activate(dim);
            ActiveWorld.Update(Vector3.One);
            ActiveWorld.TickEntities();
            ActiveWorld.DoScheduledTick();
            ActiveWorld.DoRandomTick();
            TickMobSpawning();

            AdoptNewEntities();
        }

        Activate(mDims[0]);
        TickWeather();

        foreach (var p in mPlayers)
        {
            Activate(DimOf(p));
            DropStaleFishingLine(p);
            CheckFallDamage(p);
            TickEnvironmentalDamage(p);
            if (p.HurtCooldownTicks > 0) p.HurtCooldownTicks--;
            p.Entity.TickStuckArrows();
        }

        TickPeacefulHeal();

        foreach (var dim in mDims)
        {
            Activate(dim);
            ActiveWorld.Streamer.Update(ObserversIn(dim));
        }

        foreach (var p in mPlayers)
        {
            Activate(DimOf(p));
            SendChunks(p);
        }

        foreach (var o in mPlayers)
        {
            BroadcastMovement(o);
        }

        foreach (var dim in mDims)
        {
            Activate(dim);
            TickRiders();
            TickPortals();
        }

        TickSleep();
        BroadcastArmorChanges();
        BroadcastStuckArrowChanges();

        foreach (var dim in mDims)
        {
            Activate(dim);
            TickDroppedItems();
            TickFurnaces();
        }

        foreach (var p in mPlayers)
        {
            Activate(DimOf(p));
            TrackMobsFor(p);
            TrackDropsFor(p);
        }

        foreach (var dim in mDims)
        {
            Activate(dim);
            BroadcastEntityMovement();
        }

        // Last, so one packet carries everything this tick changed
        foreach (var dim in mDims)
        {
            Activate(dim);
            FlushBlockChanges();
        }

        Activate(mDims[0]);
        BroadcastTime();
        CheckKeepAliveTimeouts();

        if (mTickCount % (TickSystem.TPS * 30) == 0)
        {
            BroadcastKeepAlive();
        }

        DropDeadConnections();
        Activate(mDims[0]);

        if (++mTicksSinceSave > TickSystem.TPS * 120)
        {
            SaveEverything();
            mTicksSinceSave = 0;
        }

        mTickCount++;
        mWorldTime++;
    }

    internal void Activate(ServerDimension dim)
    {
        mActive = dim;
        mContext.World = dim.World;
        BlockEntityManager.SelectDimension(dim.Id);
    }

    private ServerDimension DimOf(ServerPlayer player) => mDims[player.Dim];

    private bool IsOccupied(ServerDimension dim) => mPlayers.Any(p => p.Dim == dim.Id);

    private List<ChunkObserver> ObserversIn(ServerDimension dim) =>
        mPlayers.Where(p => p.Dim == dim.Id)
            .Select(p => new ChunkObserver(p.EntityId, p.Position, p.ViewDistanceChunks))
            .ToList();

    private T Within<T>(ServerDimension dim, Func<T> work)
    {
        var previous = mActive;
        Activate(dim);
        try
        {
            return work();
        }
        finally
        {
            Activate(previous);
        }
    }

    private float MeasureDelta()
    {
        long now = Stopwatch.GetTimestamp();
        float dt = (now - mLastTimestamp) / (float)Stopwatch.Frequency;
        mLastTimestamp = now;
        return MathF.Min(dt, .25f);
    }

    private void DrainInbox(ServerPlayer player)
    {
        const int MAX_PER_TICK = 64;

        for (int i = 0; i < MAX_PER_TICK; i++)
        {
            if (!player.Connection.Inbox.TryDequeue(out var packet)) return;

            // Any packet proves the connection is alive; KeepAlive covers a player standing still
            player.LastKeepAlive = Environment.TickCount64;

            // A handler that throws on a bad packet disconnects that player, not the whole server
            try
            {
                Handle(player, packet);
            }
            catch (Exception e)
            {
                mLog.Log(LogLevel.Warning, $"{player.Name}: error handling {packet.Id}: {e.Message}");
                player.Connection.Kick("Internal server error");
                return;
            }
        }
    }

    private void Handle(ServerPlayer player, Packet packet)
    {
        var r = packet.OpenBody();
        switch (packet.Id)
        {
            case PacketId.PlayerPosition:
            case PacketId.PlayerLook:
            case PacketId.PlayerPositionLook: HandleMovement(player, packet.Id, r); break;
            case PacketId.PlayerDigging: HandleDigging(player, r); break;
            case PacketId.PlayerBlockPlacement: HandlePlacement(player, r); break;
            case PacketId.ChatMessage: HandleChat(player, r.ReadString()); break;
            case PacketId.HoldingChange:
                player.HeldSlot = r.ReadShort();
                BroadcastHeldItem(player);
                break;

            case PacketId.Animation:
                BroadcastExcept(player, PacketId.Animation, w =>
                {
                    w.WriteInt(player.EntityId);
                    w.WriteByte(1);
                });
                break;

            case PacketId.UseEntity: HandleUseEntity(player, r); break;
            case PacketId.AttachEntity: HandleAttach(player, r); break;
            case PacketId.UpdateSign: HandleUpdateSign(player, r); break;
            case PacketId.Respawn: HandleRespawn(player, r); break;
            case PacketId.EntityAction: HandleEntityAction(player, r); break;

            case PacketId.WindowClick: HandleWindowClick(player, r); break;
            case PacketId.WindowDrag: HandleWindowDrag(player, r); break;
            case PacketId.CloseWindow: HandleCloseWindow(player, r); break;

            case PacketId.KeepAlive: break;
            default: break; // unknown ids are ignored, never fatal
        }
    }

    internal void SendTo(ServerPlayer p, PacketId id, Action<NetStream> write) => p.Connection.Send(id, write);

    internal void Broadcast(PacketId id, Action<NetStream> write)
    {
        foreach (var p in mPlayers)
        {
            p.Connection.Send(id, write);
        }
    }

    internal void BroadcastExcept(ServerPlayer except, PacketId id, Action<NetStream> write)
    {
        foreach (var p in mPlayers)
        {
            if (p != except && p.Dim == except.Dim)
            {
                p.Connection.Send(id, write);
            }
        }
    }

    private void BroadcastKeepAlive() => Broadcast(PacketId.KeepAlive, _ => { });

    internal IEnumerable<ServerPlayer> ViewersOf(Vector3i blockPos)
    {
        var coord = ChunkCoord.FromWorldBlock(blockPos.X, blockPos.Z);
        return mPlayers.Where(p => p.Dim == mActive.Id && p.SentChunks.Contains(coord));
    }

    private Task mSaveInFlight = Task.CompletedTask;

    private static string DirOf(ServerDimension dim) =>
        dim.Id == 0 ? Serialization.SaveLocation() : Serialization.NetherSaveLocation();

    /// <param name="blocking">Shutdown: waits for the write to finish before returning.</param>
    private void SaveEverything(bool blocking = false)
    {
        // Skip if the previous save is still writing, so two writers never share chunk files
        if (!mSaveInFlight.IsCompleted && !blocking)
            return;

        mLog.Log(LogLevel.Info, "Saving chunks");

        // Snapshot dirty chunks on the tick thread so the background write can't race live edits
        var dirtySnapshots = new List<(Chunk Chunk, string Dir)>();
        var entityFiles = new List<(SavedEntityFile File, string Dir)>();
        foreach (var dim in mDims)
        {
            string dir = DirOf(dim);
            entityFiles.Add((new SavedEntityFile()
            {
                Paintings = WorldEntitySerializer.SavePaintings(dim.World.Entities),
                Entities = WorldEntitySerializer.Save(dim.World.Entities),
            }, dir));

            // Cleared now, so a change while the snapshot is written still gets the next save
            var dirty = dim.World.LoadedChunks.Where(c => c.NeedsSave).ToList();
            foreach (var c in dirty)
            {
                c.NeedsSave = false;
            }
            
            dim.World.Portals.Save();

            dirtySnapshots.AddRange(dirty.Select(c => (c.SnapshotForSave(), dir)));
        }

        BlockEntityManager.SaveAll(Serialization.SaveLocation());

        var snapshot = mPlayers.Select(SnapshotPlayer).ToList();

        void Write()
        {
            try
            {
                foreach (var (chunk, dir) in dirtySnapshots)
                {
                    Serialization.SaveChunk(chunk, dir);
                }

                foreach (var (file, dir) in entityFiles)
                {
                    Serialization.SaveEntityFile(dir, file);
                }

                foreach (var s in snapshot)
                {
                    WritePlayerFile(s);
                }
            }
            catch (Exception e)
            {
                mLog.Log(LogLevel.Error, $"Save failed: {e}");
            }
        }

        if (blocking)
        {
            // Inline on the tick thread, since the window's Closing handler is waiting on it with a timeout
            mSaveInFlight.Wait(TimeSpan.FromSeconds(10));
            Write();
            return;
        }

        mSaveInFlight = Task.Run(Write);
    }
}