using DCI.Net;

namespace DCI.Server;

public sealed partial class DCIServer
{

    private const long LOGIN_TIMEOUT_MS = 30_000;

    private void AcceptPendingLogins()
    {
        int count = mPending.Count; // bounded, so requeued entries aren't looped over forever

        for (int i = 0; i < count; i++)
        {
            if (!mPending.TryDequeue(out var conn)) return;
            if (!conn.IsConnected) continue;
            if (!conn.Inbox.TryDequeue(out var packet))
            {
                if (Environment.TickCount64 - conn.AcceptedAt > LOGIN_TIMEOUT_MS)
                {
                    conn.Kick("Took too long to log in");
                    continue;
                }

                mPending.Enqueue(conn);
                continue;
            }

            var r = packet.OpenBody();

            if (packet.Id == PacketId.Handshake)
            {
                string name = r.ReadString();
                conn.PendingName = name;
                // A lone dash means offline mode: no account check
                conn.Send(PacketId.Handshake, w => w.WriteString("-"));
                mPending.Enqueue(conn);
                continue;
            }

            if (packet.Id != PacketId.LoginRequest)
            {
                conn.Kick("Protocol error");
                continue;
            }

            int protocol = r.ReadInt();
            string username = r.ReadString();
            r.ReadLong();
            r.ReadByte(); // client sends seed+dimension here; both ignored

            if (protocol != Protocol.VERSION)
            {
                conn.Kick("Outdated client!");
                continue;
            }

            if (mPlayers.Count >= mProps.MaxPlayers)
            {
                conn.Kick("The server is full!");
                continue;
            }

            if (mProps.IsBanned(username))
            {
                conn.Kick("You are banned from this server!");
                continue;
            }

            if (mProps.IsWhitelistEnabled && !mProps.IsWhitelisted(username))
            {
                conn.Kick("You are not white-listed!");
                continue;
            }

            if (mPlayers.Any(p => p.Name == username))
            {
                conn.Kick("That name is already taken");
                continue;
            }

            var player = CreateOrLoadPlayer(username, conn);

            // Seeds the speed check with their position; a fresh connection has no teleport ack to wait for
            player.LastGoodPosition = player.Position;
            player.HasMoved = true;

            player.ResetEnvironment(BREATH_MAX_TICKS);

            mPlayers.Add(player);
            player.Inventory.ItemBroke += broken => BroadcastItemBreak(player, broken);
            Activate(DimOf(player));
            ActiveWorld.AddEntity(player.Entity);
            ActiveWorld.Players.Add(player.Entity);

            SendTo(player, PacketId.LoginRequest, w =>
            {
                w.WriteInt(player.EntityId);
                w.WriteString("");
                w.WriteLong(ActiveWorld.Seed);
                w.WriteByte((byte)player.Dim); // 0 = Overworld, 1 = Nether
            });

            SendTo(player, PacketId.SpawnPosition, w =>
            {
                w.WriteInt(mSpawn.X);
                w.WriteInt(mSpawn.Y);
                w.WriteInt(mSpawn.Z);
            });

            SendTo(player, PacketId.PlayerPositionLook, w => WritePositionLook(w, player));

            // Send window 0 straight away so their saved inventory shows before the first pickup
            SendInventory(player);
            BroadcastHeldItem(player);
            SendWeather(player);
            SendGameMode(player);

            mLog.Log(LogLevel.Info, $"{username} [{RemoteAddress(conn)}] logged in with entity id {player.EntityId}");
            Broadcast(PacketId.ChatMessage, w => w.WriteString($"§e{username} joined the game"));

            BroadcastExcept(player, PacketId.NamedEntitySpawn, w => WriteNamedSpawn(w, player));
            foreach (var other in mPlayers.Where(p => p != player && p.Dim == player.Dim))
            {
                SendTo(player, PacketId.NamedEntitySpawn, w => WriteNamedSpawn(w, other));
                SendHeldItem(player, other);
                SendArmor(player, other);
                SendStuckArrows(player, other);
                SendAttach(player, other);
                SendSneak(player, other);
            }
        }
    }

    private void DropDeadConnections()
    {
        for (int i = mPlayers.Count - 1; i >= 0; i--)
        {
            if (mPlayers[i].Connection.IsConnected) continue;

            var gone = mPlayers[i];

            // Close their windows so no session keeps a cursor stack or broadcasts to a dead connection
            Activate(DimOf(gone));
            CloseAllWindows(gone);
            ReleaseVehicle(gone);
            gone.Entity.ActiveBobber?.IsAlive = false;
            SavePlayer(gone);
            ActiveWorld.RemoveEntity(gone.Entity);
            ActiveWorld.Players.Remove(gone.Entity);
            mPlayers.RemoveAt(i);

            mLog.Log(LogLevel.Info, $"{gone.Name} lost connection: {gone.Connection.KickReason ?? "disconnect"}");
            Broadcast(PacketId.DestroyEntity, w => w.WriteInt(gone.EntityId));
            Broadcast(PacketId.ChatMessage, w => w.WriteString($"§e{gone.Name} left the game"));
        }
    }
}