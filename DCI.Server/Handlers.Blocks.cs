
using DCI.BlockEntities;
using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Terrain.Blocks.Interaction;

namespace DCI.Server;

public sealed partial class DCIServer
{
    private const float BLOCK_REACH = 7f;

    /// <summary>A dig is accepted at half its expected time: rejects instant break claims, tolerates a laggy frame.</summary>
    private const float DIG_TIME_TOLERANCE = 0.5f;

    private void HandleDigging(ServerPlayer player, NetStream r)
    {
        byte status = r.ReadByte(); // 0 start, 2 finished
        int x = r.ReadInt();
        byte y = r.ReadByte();
        int z = r.ReadInt();
        r.ReadByte(); // face

        // This packet doubles as "drop what I'm holding": status 4 drops one, 3 the whole stack, with no position
        if (status is 3 or 4)
        {
            DropHeldItem(player, wholeStack: status == 3);
            return;
        }

        var pos = new Vector3i(x, y, z);

        // Status 0 means the client started digging, which the timing check below relies on
        if (status == 0)
        {
            player.DiggingAt = pos;
            player.DiggingSinceTick = mTickCount;

            if (InReach(player, pos))
            {
                BlockRegistry.Get(ActiveWorld.GetBlock(pos)).OnPunched(ActiveWorld, pos.X, pos.Y, pos.Z);
            }

            return;
        }

        if (status != 2)
            return;

        var block = ActiveWorld.GetBlock(pos);

        if (block == BlockType.Air)
            return;

        if (block == BlockType.Bedrock && !player.IsOp)
            return;

        if (!InReach(player, pos) || !DigTookLongEnough(player, pos, block))
        {
            // Send the real block back, so a rejected break doesn't leave a hole on their screen
            SendBlockTo(player, pos);
            return;
        }

        player.DiggingAt = null;

        int heldIndex = PlayerInventory.HOTBAR_START +
                        Math.Clamp((int)player.HeldSlot, 0, PlayerInventory.HOTBAR_SLOTS - 1);

        var tool = player.Inventory.GetSlot(heldIndex) is { IsBlock: false } heldItem
                   && ItemRegistry.Get(heldItem.Item) is { IsTool: true } definition
            ? definition
            : null;

        bool tierMet = BlockRegistry.Get(block).CanHarvestWith(tool);

        var drop = tierMet ? BlockRegistry.GetDrop(block, (byte)ActiveWorld.GetMetadata(pos), tool) : null;

        if (tool != null)
        {
            player.Inventory.DamageTool(heldIndex);
            SendInventory(player);
        }

        CloseWindowsAt(pos);

        if (SlabTable.IsDouble(block, out var singleSlab))
        {
            ActiveWorld.SetBlock(pos, singleSlab);
            BroadcastEffect(pos, EffectId.BlockBreak, (int)block, except: player);
            if (drop is { } slabDrop && player.Inventory.AddGetRemainder(slabDrop) is { } slabLeft)
            {
                SpawnDrop(pos.ToVector3() + new Vector3(.5f, .25f, .5f), slabLeft, player);
            }
            
            SendInventory(player);
            return;
        }

        // Read before the block goes: the effect carries it so other clients can colour wool debris
        byte brokenMeta = (byte)ActiveWorld.GetMetadata(pos.X, pos.Y, pos.Z);

        if (block == BlockType.DoubleChest)
        {
            BlockPlacer.BreakDoubleChest(ActiveWorld, pos, (at, item) => SpawnDrop(at, item, player));
        }
        else
        {
            BlockEntityManager.DestroyAt(pos, ActiveWorld);
        }

        ActiveWorld.SetBlock(pos, BlockType.Air);

        FallingBlockEntity.CollapseColumnAbove(ActiveWorld, pos, RegisterFallingBlock);

        // Everyone in range hears the break and sees the particles; the digger already played them locally
        BroadcastEffect(pos, EffectId.BlockBreak, (int)block | brokenMeta << 8, except: player);

        if (drop is { } dropped)
        {
            if (player.Inventory.AddGetRemainder(dropped) is { } leftover)
            {
                SpawnDrop(pos.ToVector3() + new Vector3(0.5f, 0.25f, 0.5f), leftover, player);
            }

            SendInventory(player);
        }
    }

    private void HandlePlacement(ServerPlayer player, NetStream r)
    {
        int x = r.ReadInt();
        byte y = r.ReadByte();
        int z = r.ReadInt();
        byte direction = r.ReadByte();
        r.ReadItem(); // what the client claims to hold; not trusted

        // Direction 255 with y 255 means using an item in the air: nothing to place against, but bows and buckets still work
        bool hasTarget = direction <= 5;
        var clicked = new Vector3i(x, y, z);

        if (hasTarget && TryOpenContainer(player, clicked))
            return;

        if (hasTarget)
        {
            // Block code asks GameContext for the player, so it's told which one for the length of this call
            bool handled;
            mContext.ActingPlayer = player;
            try
            {
                handled = BlockRegistry.Get(ActiveWorld.GetBlock(clicked))
                    .OnRightClick(ActiveWorld, clicked.X, clicked.Y, clicked.Z);
            }
            finally
            {
                mContext.ActingPlayer = null;
            }

            if (handled)
            {
                SendTo(player, PacketId.UpdateHealth, w => w.WriteShort((short)player.Entity.Health));
                SendInventory(player);
                return;
            }
        }

        // The held slot comes from the server's record, not the packet
        int heldIndex = PlayerInventory.HOTBAR_START +
                        Math.Clamp((int)player.HeldSlot, 0, PlayerInventory.HOTBAR_SLOTS - 1);

        if (player.Inventory.GetSlot(heldIndex) is not { } heldStack)
            return;

        if (!heldStack.IsBlock)
        {
            UseHeldItem(player, heldStack, heldIndex, clicked, hasTarget ? clicked + FaceOffset(direction) : null);
            return;
        }

        if (!hasTarget)
            return;

        var placePos = clicked + FaceOffset(direction);

        if (!InReach(player, placePos))
        {
            SendBlockTo(player, placePos);
            return;
        }

        float yaw = float.DegreesToRadians(player.Yaw), pitch = float.DegreesToRadians(player.Pitch);
        var request = new PlacementRequest()
        {
            Block = heldStack.Block,
            Metadata = heldStack.Metadata,
            Front = new Vector3(MathF.Cos(pitch) * MathF.Cos(yaw), MathF.Sin(pitch), MathF.Cos(pitch) * MathF.Sin(yaw)),
            YawDegrees = player.Yaw,
            IsSneaking = false, // not sent by the client; only picks a door's other hinge
            PlayerBox = player.Entity.GetBoundingBox(),
            AllowCombine = true,
            SpawnFalling = true,
            OnFallingBlock = RegisterFallingBlock,
        };

        mContext.ActingPlayer = player;
        bool placed;
        try
        {
            placed = BlockPlacer.TryPlace(ActiveWorld, clicked, placePos, request);
        }
        finally
        {
            mContext.ActingPlayer = null;
        }

        if (!placed)
        {
            // Rejected: the client predicted it, so tell it what is really there
            SendBlockTo(player, placePos);
            return;
        }

        player.Inventory.ConsumeOne(heldIndex);
        SendInventory(player);
        BroadcastHeldItem(player);
    }

    private static void RegisterFallingBlock(FallingBlockEntity entity)
    {
        entity.AssignNetworkId(Entity.AllocateId());
        entity.LastSentPosition = entity.Position;
    }

    private bool InReach(ServerPlayer player, Vector3i pos)
    {
        var centre = pos.ToVector3() + new Vector3(0.5f, 0.5f, 0.5f);
        var eyes = player.Position + new Vector3(0f, 1.62f, 0f);

        return (centre - eyes).Length() <= BLOCK_REACH;
    }

    private bool DigTookLongEnough(ServerPlayer player, Vector3i pos, BlockType block)
    {
        int heldIndex = PlayerInventory.HOTBAR_START +
                        Math.Clamp((int)player.HeldSlot, 0, PlayerInventory.HOTBAR_SLOTS - 1);

        int required = RequiredDigTicks(block, player.Inventory.GetSlot(heldIndex));
        if (required == 0)
            return true;

        if (player.DiggingAt != pos)
            return false;

        return mTickCount - player.DiggingSinceTick >= required * DIG_TIME_TOLERANCE;
    }

    private void SendBlockTo(ServerPlayer player, Vector3i pos) =>
        SendTo(player, PacketId.BlockChange, w =>
        {
            w.WriteInt(pos.X);
            w.WriteByte((byte)pos.Y);
            w.WriteInt(pos.Z);
            w.WriteByte((byte)ActiveWorld.GetBlock(pos));
            w.WriteByte((byte)ActiveWorld.GetMetadata(pos));
        });

    /// <summary>Runs the item's own OnUse on the server (buckets, TNT, paintings, arrows), which owns the world and inventory.</summary>
    private void UseHeldItem(ServerPlayer player, ItemStack stack, int heldIndex, Vector3i clicked, Vector3i? target)
    {
        var item = ItemRegistry.Get(stack.Item);

        if (item.IsFood)
        {
            if (player.Entity.Health >= player.Entity.MaxHealth)
                return;

            player.Entity.Health = Math.Min(player.Entity.Health + item.FoodRestore, player.Entity.MaxHealth);
            SendTo(player, PacketId.UpdateHealth, w => w.WriteShort((short)player.Entity.Health));

            var foodReplacement = item.ReplacementAfterUse(stack);
            if (foodReplacement.HasValue)
            {
                player.Inventory.SetSlot(heldIndex, foodReplacement.Value);
            }
            else
            {
                player.Inventory.ConsumeOne(heldIndex);
            }
            SendInventory(player);
            BroadcastHeldItem(player);
            return;
        }

        // Item code asks GameContext for the player and inventory, so it's told which for the length of this call
        bool used;
        mContext.ActingPlayer = player;

        try
        {
            used = item.SkipBlockRaycast
                ? item.OnUse(ActiveWorld, Vector3i.Zero, null)
                : target.HasValue && item.OnUse(ActiveWorld, clicked, target);
        }
        finally
        {
            mContext.ActingPlayer = null;
        }

        if (!used || IsCreative)
            return;

        var replacement = item.ReplacementAfterUse(stack);

        if (replacement.HasValue)
        {
            player.Inventory.SetSlot(heldIndex, replacement);
        }
        else if (item.IsTool)
        {
            player.Inventory.DamageTool(heldIndex);
        }
        else
        {
            player.Inventory.ConsumeOne(heldIndex);
        }

        SendInventory(player);
        BroadcastHeldItem(player);
    }

    private void DropHeldItem(ServerPlayer player, bool wholeStack)
    {
        int heldIndex = PlayerInventory.HOTBAR_START +
                        Math.Clamp((int)player.HeldSlot, 0, PlayerInventory.HOTBAR_SLOTS - 1);

        if (player.Inventory.GetSlot(heldIndex) is not { } held)
            return;

        int count = wholeStack ? held.Count : 1;
        if (wholeStack)
        {
            player.Inventory.SetSlot(heldIndex, null);
        }
        else
        {
            player.Inventory.ConsumeOne(heldIndex);
        }
        SendInventory(player);
        BroadcastHeldItem(player);

        var forward = ForwardFromYaw(player.Yaw);
        var origin = player.Position + new Vector3(0f, 1.3f, 0f) + forward * 0.5f;

        SpawnDrop(origin, held.WithCount(count), player, forward * 5f + new Vector3(0f, 2f, 0f), DroppedItemEntity.THROWN_PICKUP_DELAY);
    }
}