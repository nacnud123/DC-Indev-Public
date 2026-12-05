using DCI.Core;
using DCI.Net;
using DCI.Terrain.Blocks;

namespace DCI.Server;

public sealed partial class DCIServer
{
    private const double MAX_WORLD_COORD = 32_000_000;

    private const float MAX_MOVE_SQUARED = 100f;

    private const float TELEPORT_ACK_TOLERANCE = 0.5f;

    private void HandleMovement(ServerPlayer player, PacketId id, NetStream r)
    {
        var before = player.Position;
        bool moved = false;

        if (id is PacketId.PlayerPosition or PacketId.PlayerPositionLook)
        {
            double x = r.ReadDouble();
            r.ReadDouble();
            double y = r.ReadDouble();
            double z = r.ReadDouble();

            // The rest of the packet can be skipped, since each packet has its own stream
            if (!AcceptPosition(player, x, y, z))
                return;
            moved = true;
        }

        if (id is PacketId.PlayerLook or PacketId.PlayerPositionLook)
        {
            player.Yaw = r.ReadFloat();
            player.Pitch = r.ReadFloat();
            player.Entity.Yaw = player.Yaw;
        }

        if (r.ReadBool() && moved)
        {
            TrackFootsteps(player, before);
        }

        // Moves the server's camera with the player so arrows, snowballs and bobbers launch from the right place
        player.Entity.Camera.Position = player.Position + new Vector3(0f, player.Entity.EyeHeight, 0f);
        player.Entity.Camera.SetRotation(player.Pitch, player.Yaw);
    }

    private bool AcceptPosition(ServerPlayer player, double x, double y, double z)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z) ||
            Math.Abs(x) > MAX_WORLD_COORD || Math.Abs(z) > MAX_WORLD_COORD)
        {
            player.Connection.Kick("Illegal position");
            return false;
        }

        var position = new Vector3((float)x, (float)y, (float)z);

        // A teleport we sent is still in flight, so positions from before it are ignored
        if (!player.HasMoved)
        {
            if (Vector3.DistanceSquared(position, player.LastGoodPosition) <
                TELEPORT_ACK_TOLERANCE * TELEPORT_ACK_TOLERANCE)
            {
                player.HasMoved = true;
            }

            return false;
        }

        if (Vector3.DistanceSquared(position, player.LastGoodPosition) > MAX_MOVE_SQUARED)
        {
            mLog.Log(LogLevel.Warning, $"{player.Name} moved too quickly!");
            TeleportPlayer(player, player.LastGoodPosition);
            return false;
        }

        player.Position = position;
        player.LastGoodPosition = position;

        // The entity is a proxy here, so its target follows the accepted position
        player.Entity.NetTargetPosition = position;
        return true;
    }

    private void TrackFootsteps(ServerPlayer player, Vector3 before)
    {
        var now = player.Position;
        float dx = now.X - before.X, dz = now.Z - before.Z;
        player.WalkDistance += MathF.Sqrt(dx * dx + dz * dz) * 0.6f;
        if (player.WalkDistance <= player.NextStepDistance)
            return;

        player.NextStepDistance = (int)player.WalkDistance + 1;
        int bx = (int)MathF.Floor(now.X), by = (int)MathF.Floor(now.Y - 0.05f), bz = (int)MathF.Floor(now.Z);
        BlockRegistry.Get(ActiveWorld.GetBlock(bx, by, bz)).OnEntityWalking(ActiveWorld, bx, by, bz, GameContext.Current.GameRandom);
    }

    private void BroadcastMovement(ServerPlayer player) =>
        SendMovement(player.Entity, player.Yaw, viewer => viewer != player && viewer.Dim == player.Dim);
}
