
using DCI.Core;
using DCI.Net;
using DCI.Terrain;
using DCI.Terrain.Infinite;

namespace DCI.Server;

public sealed partial class DCIServer
{

    private void TickPortals()
    {
        foreach (var player in mPlayers.Where(p => p.Dim == mActive.Id).ToList())
        {
            // Ticked while dead too, so the charge drains
            if (player.Entity.TickPortal(out _) && !player.IsDead && player.RiddenVehicle == null)
            {
                TravelThroughPortal(player);
            }
        }
    }

    private void TravelThroughPortal(ServerPlayer player)
    {
        TravelToDimension(player, player.Dim == 0 ? 1 : 0);
        mLog.Log(LogLevel.Info, $"{player.Name} went through a portal to the {mDims[player.Dim].Name}");
    }

    private void TravelToDimension(ServerPlayer player, int target)
    {
        var destination = mDims[target];

        // Horizontal distances scale 8 to 1 between the dimensions; height doesn't scale
        Vector3 from = player.Position;
        Vector3 scaled = target == 1
            ? new Vector3(from.X / 8f, from.Y, from.Z / 8f)
            : new Vector3(from.X * 8f, from.Y, from.Z * 8f);

        Vector3 arrival = Within(destination, () =>
        {
            var linked = PortalGenerator.LinkTarget(ActiveWorld, scaled);
            ActiveWorld.PrimeAround(linked, radiusChunks: 2, alsoKeep: ObserversIn(destination));
            return PortalGenerator.FindOrCreatePortal(ActiveWorld, linked);
        });

        MovePlayerToDimension(player, target, arrival);

        player.Entity.OnPortalTravel();
    }

    /// <summary>Moves a player into another dimension at position; Respawn tells the client to build a fresh world for it.</summary>
    private void MovePlayerToDimension(ServerPlayer player, int dimension, Vector3 position)
    {
        var from = DimOf(player);
        var to = mDims[dimension];

        ReleaseVehicle(player);
        CloseAllWindows(player);
        player.Entity.ActiveBobber?.IsAlive = false;
        player.Entity.ActiveBobber = null;

        foreach (var other in mPlayers.Where(p => p != player && p.Dim == from.Id))
        {
            SendTo(other, PacketId.DestroyEntity, w => w.WriteInt(player.EntityId));
        }

        from.World.RemoveEntity(player.Entity); // marks it dead; it is not being destroyed, so revive it below
        from.World.Players.Remove(player.Entity);

        // What they had been shown belongs to the old world (their client throws that world away on Respawn)
        player.SentChunks.Clear();
        player.TrackedEntities.Clear();
        player.TrackedDrops.Clear();
        player.DiggingAt = null;

        player.Dim = dimension;
        player.Entity.IsAlive = true;
        player.Position = position;
        player.Entity.NetTargetPosition = position;
        player.LastGoodPosition = position;
        player.LastY = position.Y;
        player.FallDistance = 0f;
        player.HasMoved = false; // wait for the client to echo the arrival before trusting movement again

        Within(to, () =>
        {
            to.World.AddEntity(player.Entity);
            to.World.Players.Add(player.Entity);
            return 0;
        });

        SendTo(player, PacketId.Respawn, w => w.WriteByte((byte)dimension));
        SendTo(player, PacketId.PlayerPositionLook, w => WritePositionLook(w, player));

        foreach (var other in mPlayers.Where(p => p != player && p.Dim == dimension))
        {
            SendTo(other, PacketId.NamedEntitySpawn, w => WriteNamedSpawn(w, player));
            SendHeldItem(other, player);
            SendArmor(other, player);
            SendStuckArrows(other, player);
            SendAttach(other, player);
            SendSneak(other, player);
            SendTo(player, PacketId.NamedEntitySpawn, w => WriteNamedSpawn(w, other));
            SendHeldItem(player, other);
            SendArmor(player, other);
            SendStuckArrows(player, other);
            SendAttach(player, other);
            SendSneak(player, other);
        }
    }
}
