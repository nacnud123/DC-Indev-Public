
using DCI.BlockEntities;
using DCI.Items;
using DCI.Net;
using DCI.Saving;
using DCI.Terrain;
using DCI.Terrain.Infinite;
using DCI.Terrain.Blocks;

namespace DCI.Server;

public sealed partial class DCIServer
{
    private Vector3i mSpawn;
    private long mWorldTime;
    private long mTickCount;

    internal static Vector3i FaceOffset(byte face) => face switch
    {
        0 => new Vector3i(0, -1, 0),
        1 => new Vector3i(0,  1, 0),
        2 => new Vector3i(0, 0, -1),
        3 => new Vector3i(0, 0,  1),
        4 => new Vector3i(-1, 0, 0),
        _ => new Vector3i( 1, 0, 0),
    };

    internal static Vector3i ToBlockPos(Vector3 p) =>
        new((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y), (int)MathF.Floor(p.Z));

    internal static Vector3 ForwardFromYaw(float yawDegrees)
    {
        float rad = float.DegreesToRadians(yawDegrees);
        return Vector3.Normalize(new Vector3(MathF.Cos(rad), 0f, MathF.Sin(rad)));
    }

    /// <summary>Ticks a block should take to dig, matching Player.Interaction's mining maths; change both together.</summary>
    internal static int RequiredDigTicks(BlockType block, ItemStack? heldItem)
    {
        float hardness = BlockRegistry.GetHardness(block);
        if (hardness <= 0f)
            return 0;

        float speed = 1f;
        if (heldItem is { IsBlock: false } item)
        {
            var def = ItemRegistry.Get(item.Item);
            if (def.IsTool)
            {
                bool correctTool = def.ToolType == BlockRegistry.Get(block).PreferredTool;

                speed = correctTool ? def.MiningSpeed : 30f / 100f;
            }
        }

        // Generous: dig checks exist to stop absurd claims, not to police a 50ms timing difference
        return Math.Max(1, (int)(hardness * 20f / speed * 0.7f));
    }

    internal void TeleportPlayer(ServerPlayer player, Vector3 destination, int? dimension = null)
    {
        if (dimension is { } target && target != player.Dim)
        {
            MovePlayerToDimension(player, target, destination);
            return;
        }

        player.Position = destination;

        // Arms the teleport handshake in AcceptPosition, so the speed check doesn't pull them back
        player.LastGoodPosition = destination;
        player.HasMoved = false;

        SendTo(player, PacketId.PlayerPositionLook, w => WritePositionLook(w, player));

        player.SentChunks.Clear();
        player.TrackedEntities.Clear();

        BroadcastExcept(player, PacketId.EntityTeleport, w =>
        {
            w.WriteInt(player.EntityId);
            w.WriteFixedPos(destination);
            w.WriteAngle(player.Yaw);
            w.WriteAngle(player.Pitch);
        });
    }

    internal void NotifyPushed(GameEntity.Player entity)
    {
        var player = mPlayers.FirstOrDefault(p => p.Entity == entity);
        if (player == null)
            return;

        // The entity is a proxy here: its tick eases toward NetTargetPosition, which would pull it back
        player.Entity.NetTargetPosition = player.Position;
        player.LastGoodPosition = player.Position;
        player.HasMoved = false;

        SendTo(player, PacketId.PlayerPositionLook, w => WritePositionLook(w, player));
    }

    internal Vector3 FindSafeSpawn(Vector3i near)
    {
        for (int y = Chunk.HEIGHT - 2; y > 1; y--)
        {
            if (!BlockRegistry.IsSolid(ActiveWorld.GetBlock(near.X, y - 1, near.Z))) continue;
            if (ActiveWorld.GetBlock(near.X, y, near.Z) != BlockType.Air) continue;
            if (ActiveWorld.GetBlock(near.X, y + 1, near.Z) != BlockType.Air) continue;

            return new Vector3(near.X + 0.5f, y, near.Z + 0.5f);
        }

        return new Vector3(near.X + 0.5f, Chunk.HEIGHT / 2, near.Z + 0.5f);
    }

    /// <summary>Writes a position and look; stance (eye height) sits between x and y in both directions.</summary>
    internal static void WritePositionLook(NetStream w, ServerPlayer p)
    {
        w.WriteDouble(p.Position.X);
        w.WriteDouble(p.Position.Y + 1.62);
        w.WriteDouble(p.Position.Y);
        w.WriteDouble(p.Position.Z);
        w.WriteFloat(p.Yaw);
        w.WriteFloat(p.Pitch);
        w.WriteBool(true); // onGround
    }

    internal static void WriteNamedSpawn(NetStream w, ServerPlayer p)
    {
        w.WriteInt(p.EntityId);
        w.WriteString(p.Name);
        w.WriteFixedPos(p.Position);
        w.WriteAngle(p.Yaw);
        w.WriteAngle(p.Pitch);
        w.WriteShort(0); // held item, updated by EntityEquipment
    }

    internal static string RemoteAddress(ServerConnection conn) => conn.RemoteEndPoint ?? "?";

    private void LoadOrCreateWorlds()
    {
        Serialization.WorldName = mProps.LevelName;

        // LevelSeed is a long but World.Seed is an int, so it's narrowed here
        int seed = mProps.LevelSeed != 0 ? (int)mProps.LevelSeed : new Random().Next();

        mDims[0] = new ServerDimension() { Id = 0, World = new World(seed, WorldGenSettings.Build((int)WorldTheme.Normal)) };
        mDims[1] = new ServerDimension() { Id = 1, World = DimensionManager.CreateNetherWorld(seed) };

        Activate(mDims[0]);
        BlockEntityManager.LoadAll(Serialization.SaveLocation());

        // Mobs and paintings, each into its own dimension; ids are handed out by AdoptNewEntities on the first tick
        foreach (var dim in mDims)
        {
            if (Serialization.LoadEntityFile(DirOf(dim)) is not { } saved)
                continue;

            Activate(dim);
            WorldEntitySerializer.LoadPaintings(saved.Paintings, dim.World);
            WorldEntitySerializer.Load(saved.Entities, dim.World);
            mLog.Log(LogLevel.Info, $"Loaded {saved.Entities.Count} entities in the {dim.Name}");
        }

        Activate(mDims[0]);

        // Load the spawn chunks before anyone can join, so the first player doesn't fall into a void
        mLog.Log(LogLevel.Info, "Preparing spawn area");
        var land = ActiveWorld.FindLandSpawn(radiusChunks: 3);

        mSpawn = ToBlockPos(FindSafeSpawn(ToBlockPos(land)));

        mLog.Log(LogLevel.Info,
            $"Preparing level \"{mProps.LevelName}\" (spawn {mSpawn.X}, {mSpawn.Y}, {mSpawn.Z})");
    }

    /// <summary>Called from Program.cs on the main thread, so it only queues; RunConsoleCommand runs it on the tick thread.</summary>
    public void EnqueueConsoleCommand(string line) => mConsoleCommands.Enqueue(line);

    private void RunConsoleCommand(string line)
    {
        mLog.Log(LogLevel.Command, "> " + line);
        RunCommand(sender: null, line.TrimStart('/')); // null sender = console, always op
    }

    internal void Shutdown()
    {
        mLog.Log(LogLevel.Info, "Stopping the server");

        foreach (var p in mPlayers.ToList())
        {
            p.Connection.Kick("Server closed");
        }

        SaveEverything(blocking: true); // waits for the write, since the process exits right after
        IsRunning = false;
        mListener.Stop(); // unblocks the accept loop, which would otherwise sit on AcceptTcpClientAsync
    }
}
