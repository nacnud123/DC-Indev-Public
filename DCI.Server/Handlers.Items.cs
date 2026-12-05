
using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Terrain.Infinite;

namespace DCI.Server;

public sealed partial class DCIServer
{
    /// <summary>Pickup for every player each tick; the entity's own pickup only runs with a local player.</summary>
    private void TickDroppedItems()
    {
        foreach (var drop in ActiveWorld.Entities.OfType<DroppedItemEntity>().ToList())
        {
            if (!drop.IsAlive || drop.PickupDelay > 0)
                continue;

            foreach (var player in mPlayers.Where(p => p.Dim == mActive.Id))
            {
                if (player.IsDead)
                    continue;

                if (!drop.InPickupRange(player.Entity))
                    continue;

                var leftover = player.Inventory.AddGetRemainder(drop.Stack);

                if (leftover is { } rest && rest.Count == drop.Stack.Count)
                    continue;

                SendInventory(player);

                // Only the players who were shown this drop: to anyone else the id means nothing
                foreach (var viewer in mPlayers.Where(v => v.TrackedDrops.Contains(drop.Id)))
                {
                    SendTo(viewer, PacketId.CollectItem, w =>
                    {
                        w.WriteInt(drop.Id);
                        w.WriteInt(player.EntityId);
                    });
                }

                drop.IsAlive = false;

                if (leftover is { } remainder)
                {
                    SpawnDrop(drop.Position, remainder, player);
                }

                break;
            }
        }
    }

    private static void DropStaleFishingLine(ServerPlayer player)
    {
        if (player.Entity.ActiveBobber is not { IsAlive: true } bobber)
            return;

        int slot = PlayerInventory.HOTBAR_START + Math.Clamp((int)player.HeldSlot, 0, PlayerInventory.HOTBAR_SLOTS - 1);
        bool holdingRod = player.Inventory.GetSlot(slot) is { IsBlock: false } held && held.Item == ItemType.FishingRod;

        if (!holdingRod || player.IsDead)
        {
            bobber.IsAlive = false;
            player.Entity.ActiveBobber = null;
        }
    }

    internal void SpawnDrop(Vector3 position, ItemStack stack, ServerPlayer? thrower, Vector3 velocity = default,
        int pickupDelay = DroppedItemEntity.PICKUP_DELAY)
    {
        var drop = new DroppedItemEntity(position, stack) { Velocity = velocity, PickupDelay = pickupDelay };
        drop.AssignNetworkId(Entity.AllocateId());
        drop.LastSentPosition = position;
        ActiveWorld.AddEntity(drop);

    }

    private void TrackDropsFor(ServerPlayer player)
    {
        var visible = ActiveWorld.Entities.OfType<DroppedItemEntity>()
            .Where(d => d.IsAlive && player.SentChunks.Contains(ChunkCoord.FromWorldBlock(
                (int)MathF.Floor(d.Position.X), (int)MathF.Floor(d.Position.Z))))
            .ToDictionary(d => d.Id);

        foreach (var (id, drop) in visible)
        {
            if (!player.TrackedDrops.Add(id))
                continue;

            SendTo(player, PacketId.PickupSpawn, w =>
            {
                w.WriteInt(drop.Id);
                w.WriteShort(EncodeItemId(drop.Stack));
                w.WriteByte((byte)Math.Clamp(drop.Stack.Count, 0, 255));
                w.WriteShort((short)Math.Max(drop.Stack.Durability, 0));
                w.WriteFixedPos(drop.Position);
                w.WriteByte(0); // rotation, pitch and roll, unused
                w.WriteByte(0);
                w.WriteByte(0);
            });
        }

        foreach (var id in player.TrackedDrops.Where(id => !visible.ContainsKey(id)).ToList())
        {
            SendTo(player, PacketId.DestroyEntity, w => w.WriteInt(id));
            player.TrackedDrops.Remove(id);
        }
    }

    /// <summary>Same encoding NetStream.WriteItem uses; PickupSpawn splits the fields rather than sending a slot.</summary>
    private static short EncodeItemId(ItemStack stack) =>
        stack.IsBlock ? (short)stack.Block : (short)(256 + (int)stack.Item);
}
