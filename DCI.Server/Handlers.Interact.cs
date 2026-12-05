
using DCI.BlockEntities;
using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Net;

namespace DCI.Server;

public sealed partial class DCIServer
{
    private void HandleInteract(ServerPlayer player, int targetId)
    {
        var target = ActiveWorld.Entities.FirstOrDefault(e => e.Id == targetId && e is not Player && e.IsAlive);
        if (target == null || (target.Position - player.Position).Length() > REACH)
            return;

        if (target is MinecartEntity { Kind: not MinecartEntity.CartKind.Empty } cart)
        {
            UseCart(player, cart);
            return;
        }

        bool used;
        mContext.ActingPlayer = player;
        try
        {
            used = player.Entity.TryUseHeldItemOnEntity(ActiveWorld, target) || target.OnInteract(player.Entity);
        }
        finally
        {
            mContext.ActingPlayer = null;
        }

        if (!used)
            return;

        SendInventory(player);
        BroadcastHeldItem(player);

        if (EntityVariant.TryGet(target, out _))
        {
            BroadcastVariant(target);
        }
    }

    /// <summary>A client getting in or out; riding is client authoritative, so the server follows (TickRiders) and shows everyone else.</summary>
    private void HandleAttach(ServerPlayer player, NetStream r)
    {
        r.ReadInt(); // the rider id the client claims; we know who sent it
        int vehicleId = r.ReadInt();

        if (vehicleId < 0)
        {
            ReleaseVehicle(player);
            return;
        }

        var vehicle = ActiveWorld.Entities.FirstOrDefault(e => e.Id == vehicleId && e.IsAlive);
        bool canBoard = vehicle is BoatEntity or MinecartEntity {Kind: MinecartEntity.CartKind.Empty} or Pig { IsSaddled: true }
                        && vehicle.Rider == null
                        && player.RiddenVehicle == null
                        && !player.IsDead
                        && (vehicle.Position - player.Position).Length() <= REACH + 2f;

        if (!canBoard)
        {
            // Refuse: the client boarded optimistically, so put it back on its feet
            SendTo(player, PacketId.AttachEntity, w =>
            {
                w.WriteInt(player.EntityId);
                w.WriteInt(-1);
            });
            return;
        }

        player.RiddenVehicle = vehicle;
        vehicle!.Rider = player.Entity;
        vehicle.IsRemoteProxy = true; // stop simulating it here; the rider's client is
        vehicle.NetTargetPosition = vehicle.Position;
        BroadcastAttach(player, vehicle.Id);
    }

    private void BroadcastAttach(ServerPlayer player, int vehicleId) =>
        BroadcastExcept(player, PacketId.AttachEntity, w =>
        {
            w.WriteInt(player.EntityId);
            w.WriteInt(vehicleId);
        });

    internal void SendAttach(ServerPlayer to, ServerPlayer subject)
    {
        if (subject.RiddenVehicle is not { IsAlive: true } vehicle)
            return;

        SendTo(to, PacketId.AttachEntity, w =>
        {
            w.WriteInt(subject.EntityId);
            w.WriteInt(vehicle.Id);
        });
    }

    private void ReleaseVehicle(ServerPlayer player)
    {
        if (player.RiddenVehicle is not { } vehicle)
            return;

        player.RiddenVehicle = null;
        BroadcastAttach(player, -1);

        if (!vehicle.IsAlive)
            return;

        vehicle.Rider = null;
        vehicle.IsRemoteProxy = false;
        vehicle.Velocity = Vector3.Zero;
    }

    private void TickRiders()
    {
        foreach (var player in mPlayers.Where(p => p.Dim == mActive.Id))
        {
            if (player.RiddenVehicle is not { } vehicle)
                continue;

            if (!vehicle.IsAlive)
            {
                player.RiddenVehicle = null;
                SendTo(player, PacketId.AttachEntity, w =>
                {
                    w.WriteInt(player.EntityId);
                    w.WriteInt(-1);
                });
                BroadcastAttach(player, -1);
                continue;
            }

            Vector3 seat = player.Position - vehicle.RiderOffset;
            Vector3 step = seat - vehicle.Position;

            if (vehicle is BoatEntity)
            {
                // The boat eases its heading toward the rider's camera; mirror that so others see it turn
                float target = float.DegreesToRadians(player.Yaw);
                vehicle.Yaw += MathF.IEEERemainder(target - vehicle.Yaw, MathF.Tau) * 0.15f;
            }
            else if (step.X * step.X + step.Z * step.Z > 0.0004f)
            {
                vehicle.Yaw = MathF.Atan2(step.Z, step.X);
            }

            vehicle.Position = seat;
            vehicle.NetTargetPosition = seat;
            vehicle.Velocity = Vector3.Zero;
        }
    }
    
    private void UseCart(ServerPlayer player, MinecartEntity cart)
    {
        if (cart.Kind == MinecartEntity.CartKind.Storage && cart.Cargo != null)
        {
            BlockEntityManager.RegisterChest(cart.CargoKey, cart.Cargo);
            OpenWindow(player, WindowKind.Chest, cart.CargoKey, "Minecart with Chest", anchor: cart);
            return;
        }

        if (cart.Kind == MinecartEntity.CartKind.Powered
            && player.Inventory.GetSlot(PlayerInventory.HOTBAR_START + player.HeldSlot) is { IsBlock: false, Item: ItemType.Coal }
            && cart.TryFuel(player.Entity))
        {
            player.Inventory.ConsumeOne(PlayerInventory.HOTBAR_START + player.HeldSlot);
            SendInventory(player);
        }
    }
}
