
using DCI.Core;
using DCI.Net;
using DCI.Terrain;

namespace DCI.Server;

public sealed partial class DCIServer
{
    private const int SLEEP_TICKS_NEEDED = 5 * TickSystem.TPS;

    internal void NotifySleeping(ServerPlayer player)
    {
        player.SleepingSinceTick = mTickCount;
        SendTo(player, PacketId.GameState, w =>
        {
            w.WriteByte(GameStateReason.IN_BED);
            w.WriteByte(0);
        });
    }

    private void WakePlayer(ServerPlayer player)
    {
        if (player.SleepingSinceTick == ServerPlayer.NOT_SLEEPING)
            return;

        player.SleepingSinceTick = ServerPlayer.NOT_SLEEPING;
        SendTo(player, PacketId.GameState, w =>
        {
            w.WriteByte(GameStateReason.WOKEN);
            w.WriteByte(0);
        });
    }

    private void HandleEntityAction(ServerPlayer player, NetStream r)
    {
        r.ReadInt(); // the entity id the client claims; we know who sent it
        byte action = r.ReadByte();

        if (action == EntityActionId.LEAVE_BED)
        {
            player.SleepingSinceTick = ServerPlayer.NOT_SLEEPING;
        }
        else if (action is EntityActionId.CROUCH or EntityActionId.UNCROUCH)
        {
            player.IsSneaking = action == EntityActionId.CROUCH;
            BroadcastExcept(player, PacketId.EntityAction, w => WriteSneak(w, player));
        }
    }

    private static void WriteSneak(NetStream w, ServerPlayer player)
    {
        w.WriteInt(player.EntityId);
        w.WriteByte(player.IsSneaking ? EntityActionId.CROUCH : EntityActionId.UNCROUCH);
    }

    internal void SendSneak(ServerPlayer to, ServerPlayer subject)
    {
        if (subject.IsSneaking)
        {
            SendTo(to, PacketId.EntityAction, w => WriteSneak(w, subject));
        }
    }

    private void TickSleep()
    {
        if (mPlayers.Count == 0 || mPlayers.Any(p =>
                p.SleepingSinceTick == ServerPlayer.NOT_SLEEPING || mTickCount - p.SleepingSinceTick < SLEEP_TICKS_NEEDED))
            return;


        mWorldTime = (mWorldTime / 24000 + 1) * 24000;
        foreach (var p in mPlayers)
        {
            p.SleepingSinceTick = ServerPlayer.NOT_SLEEPING;
        }

        Broadcast(PacketId.TimeUpdate, w => w.WriteLong(mWorldTime));
        Broadcast(PacketId.GameState, w =>
        {
            w.WriteByte(GameStateReason.WOKEN);
            w.WriteByte(0);
        });
        Broadcast(PacketId.ChatMessage, w => w.WriteString("§eGood morning!"));
    }

    private Vector3 RespawnPointFor(ServerPlayer player) =>
        Within(mDims[0], () => RespawnPointInOverworld(player));

    private Vector3 RespawnPointInOverworld(ServerPlayer player) =>
        player.Entity.BedRespawnPosition(ActiveWorld) ?? FindSafeSpawn(mSpawn);
}
