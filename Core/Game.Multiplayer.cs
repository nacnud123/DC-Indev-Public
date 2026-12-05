
using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Terrain;
using DCI.Terrain.Infinite;
using DCI.UI;
using SilkKey = Silk.NET.Input.Key;

namespace DCI.Core;

public partial class Game
{
    private readonly Dictionary<int, RemotePlayerEntity> mRemotePlayers = new();

    private void SendLocalPosition()
    {
        if (mNetwork == null || mPlayer == null)
            return;

        mNetwork.Send(PacketId.PlayerPositionLook, w =>
        {
            w.WriteDouble(mPlayer.Position.X);
            w.WriteDouble(mPlayer.Position.Y + mPlayer.EyeHeight); // stance
            w.WriteDouble(mPlayer.Position.Y);
            w.WriteDouble(mPlayer.Position.Z);
            w.WriteFloat(mPlayer.Camera.Yaw);
            w.WriteFloat(mPlayer.Camera.Pitch);
            w.WriteBool(mPlayer.IsOnGround);
        });
    }

    private const int ITEM_ID_BASE = 256;

    private static ItemStack? DecodeHeld(short id) =>
        id < 0 ? null
        : id < ITEM_ID_BASE ? ItemStack.FromBlock((BlockType)id)
        : ItemStack.FromItem((ItemType)(id - ITEM_ID_BASE));

    private int mLastSentSlot = -1;
    private bool mWasSneakLastSent;

    private void SendSneakIfChanged()
    {
        if (mNetwork == null || mPlayer == null || mPlayer.IsSneaking == mWasSneakLastSent)
            return;

        mWasSneakLastSent = mPlayer.IsSneaking;
        byte action = mWasSneakLastSent ? EntityActionId.CROUCH : EntityActionId.UNCROUCH;
        mNetwork.Send(PacketId.EntityAction, w =>
        {
            w.WriteInt(mPlayer.Id);
            w.WriteByte(action);
        });
    }

    private void OnEntityAction(NetStream r)
    {
        int entityId = r.ReadInt();
        byte action = r.ReadByte();

        if (mRemotePlayers.TryGetValue(entityId, out var remote) && action is EntityActionId.CROUCH or EntityActionId.UNCROUCH)
            remote.IsSneaking = action == EntityActionId.CROUCH;
    }

    private void SendHeldSlotIfChanged()
    {
        if (mNetwork == null || mHotbar == null)
            return;

        int slot = mHotbar.SelectedSlotIndex;
        if (slot == mLastSentSlot)
            return;

        mLastSentSlot = slot;
        mNetwork.Send(PacketId.HoldingChange, w => w.WriteShort((short)slot));
    }

    private void OnEntityEquipment(NetStream r)
    {
        int entityId = r.ReadInt();
        short slot = r.ReadShort();
        short itemId = r.ReadShort();

        if (!mRemotePlayers.TryGetValue(entityId, out var remote))
            return;

        var stack = DecodeHeld(itemId);

        // Slot 0 is the hand, 1 to 4 boots up to helmet, so 4 minus slot is the ArmorSlot
        if (slot == 0)
            remote.HeldItem = stack;
        else if (slot is >= 1 and <= 4)
        {
            remote.Armor[4 - slot] = stack is { IsBlock: false } piece ? ItemRegistry.Get(piece.Item).ArmorTier : null;

            if (slot == 4)
                remote.HasPumpkinHead = stack is { IsBlock: true, Block: BlockType.Pumpkin };
        }
    }

    private void SendSwing() =>
        mNetwork?.Send(PacketId.Animation, w =>
        {
            w.WriteInt(mNetwork.LocalEntityId);
            w.WriteByte(1);
        });

    /// <summary>Wired in BuildNetworkSession. The local edit already happened; this reports it.</summary>
    private void HookLocalBlockEdits()
    {
        mPlayer.OnDismounted = OnLocalDismounted;

        mPlayer.OnBlockBroken = pos => mNetwork?.Send(PacketId.PlayerDigging, w =>
        {
            w.WriteByte(2); // status 2 = finished; the only one the server acts on
            w.WriteInt(pos.X);
            w.WriteByte((byte)pos.Y);
            w.WriteInt(pos.Z);
            w.WriteByte(1); // face, unused for digging
        });

        mPlayer.OnBlockBreakStarted = pos => mNetwork?.Send(PacketId.PlayerDigging, w =>
        {
            w.WriteByte(0); // status 0 = started digging
            w.WriteInt(pos.X);
            w.WriteByte((byte)pos.Y);
            w.WriteInt(pos.Z);
            w.WriteByte(1);
        });

        mPlayer.OnBlockPlaced = (clicked, target, block) => mNetwork?.Send(PacketId.PlayerBlockPlacement, w =>
        {
            w.WriteInt(clicked.X);
            w.WriteByte((byte)clicked.Y);
            w.WriteInt(clicked.Z);
            w.WriteByte(FaceBetween(clicked, target));
            w.WriteShort((short)block);
            w.WriteByte(1); // stack count
            w.WriteShort(0); // damage
        });

        mPlayer.OnBlockUsed = clicked => mNetwork?.Send(PacketId.PlayerBlockPlacement, w =>
        {
            w.WriteInt(clicked.X);
            w.WriteByte((byte)clicked.Y);
            w.WriteInt(clicked.Z);
            w.WriteByte(1); // face; unused when the click opens a container
            w.WriteItem(null); // held item is the server's own record
        });
    }

    private static byte FaceBetween(Vector3i clicked, Vector3i target)
    {
        var d = target - clicked;

        if (d.Y == -1) return 0;
        if (d.Y == 1) return 1;
        if (d.Z == -1) return 2;
        if (d.Z == 1) return 3;
        if (d.X == -1) return 4;
        if (d.X == 1) return 5;

        // Placing into the clicked cell itself (tall grass): report the face whose offset lands back on it
        return 1;
    }

    private void OnNamedEntitySpawn(NetStream r)
    {
        int entityId = r.ReadInt();
        string name = r.ReadString();
        var position = r.ReadFixedPos();
        float yaw = r.ReadAngle();
        float pitch = r.ReadAngle();
        r.ReadShort(); // held item, applied by EntityEquipment

        if (entityId == mNetwork!.LocalEntityId || mRemotePlayers.ContainsKey(entityId))
            return;

        var remote = new RemotePlayerEntity(entityId, name, position, yaw, pitch);
        mRemotePlayers[entityId] = remote;
        mWorld.AddEntity(remote);
    }

    private void OnEntityTeleport(NetStream r)
    {
        int entityId = r.ReadInt();
        var position = r.ReadFixedPos();
        float yaw = r.ReadAngle();
        float pitch = r.ReadAngle();

        if (mRemotePlayers.TryGetValue(entityId, out var remote))
        {
            remote.OnServerPosition(position, yaw, pitch);
        }
        else if (mRemoteMobs.TryGetValue(entityId, out var mob))
        {
            MoveMob(mob, position, yaw);
        }
    }

    private static void MoveMob(Entity mob, Vector3 position, float yawDegrees)
    {
        mob.NetTargetPosition = position;
        mob.Yaw = float.DegreesToRadians(yawDegrees);
    }

    /// <summary>EntityRelativeMove and EntityLookRelMove. Deltas are 1/32 of a block, signed.</summary>
    private void OnEntityRelativeMove(NetStream r, bool withLook)
    {
        int entityId = r.ReadInt();
        float dx = r.ReadSByte() / 32f;
        float dy = r.ReadSByte() / 32f;
        float dz = r.ReadSByte() / 32f;

        float yaw = 0f, pitch = 0f;
        if (withLook)
        {
            yaw = r.ReadAngle();
            pitch = r.ReadAngle();
        }

        if (mRemoteMobs.TryGetValue(entityId, out var mob))
        {
            MoveMob(mob, mob.NetTargetPosition + new Vector3(dx, dy, dz),
                    withLook ? yaw : float.RadiansToDegrees(mob.Yaw));
            return;
        }

        if (!mRemotePlayers.TryGetValue(entityId, out var remote))
            return;

        // Applied to the last server position so rounding doesn't build up
        var target = remote.ServerPosition + new Vector3(dx, dy, dz);
        remote.OnServerPosition(target,
            withLook ? yaw : -float.RadiansToDegrees(remote.ServerYaw),
            withLook ? pitch : float.RadiansToDegrees(remote.ServerPitch));
    }

    private void OnEntityLook(NetStream r)
    {
        int entityId = r.ReadInt();
        float yaw = r.ReadAngle();
        float pitch = r.ReadAngle();

        if (mRemotePlayers.TryGetValue(entityId, out var remote))
        {
            remote.OnServerLook(yaw, pitch);
        }
        else if (mRemoteMobs.TryGetValue(entityId, out var mob))
        {
            mob.Yaw = float.DegreesToRadians(yaw);
        }
    }

    private void OnDestroyEntity(NetStream r)
    {
        int entityId = r.ReadInt();

        if (!mRemotePlayers.Remove(entityId, out var remote))
        {
            if (mRemoteMobs.TryGetValue(entityId, out var gone) && mPlayer.Vehicle == gone)
            {
                mPlayer.Dismount();
            }

            RemoveRemoteMob(entityId);
            return;
        }

        mWorld.RemoveEntity(remote);
    }

    private void OnEntityAnimation(NetStream r)
    {
        int entityId = r.ReadInt();
        byte animation = r.ReadByte(); // 1 = swing, 2 = hurt (Stage 11)

        // Only the swing is drawn; without the check, being hit made everyone else swing their arm
        if (animation == AnimationId.SWING && mRemotePlayers.TryGetValue(entityId, out var remote))
        {
            remote.OnSwingArm();
        }
        else if (animation == AnimationId.SWING && mRemoteMobs.TryGetValue(entityId, out var swinger))
        {
            swinger.StartArmSwing();
        }
        if (animation == AnimationId.HURT && mRemoteMobs.TryGetValue(entityId, out var hurt))
        {
            hurt.OnHurtAnimation();
        }
        if (animation == AnimationId.DEATH && mRemoteMobs.TryGetValue(entityId, out var mob))
        {
            mob.IsAlive = false;
            OnMobDeathForAchievements(entityId, mob);
        }
    }

    private readonly Dictionary<ChunkCoord, List<(Vector3i pos, BlockType type, byte meta)>> mDeferredBlocks = new();
    private int mDeferredBlockCount;

    private const int MAX_DEFERRED_BLOCKS = 4096;

    private void OnBlockChange(NetStream r)
    {
        int x = r.ReadInt();
        int y = r.ReadByte();
        int z = r.ReadInt();
        var type = (BlockType)r.ReadByte();
        byte metadata = r.ReadByte();

        ReceiveBlockChange(x, y, z, type, metadata);
    }

    private void ReceiveBlockChange(int x, int y, int z, BlockType type, byte metadata)
    {
        var coord = ChunkCoord.FromWorldBlock(x, z);

        // The chunk may still be queued in NetworkChunkSource, waiting to integrate
        if (mWorld.Streamer.GetChunk(coord.X, coord.Z) == null)
        {
            if (mDeferredBlockCount >= MAX_DEFERRED_BLOCKS)
                return; // a client that never integrates must not grow this forever

            if (!mDeferredBlocks.TryGetValue(coord, out var pending))
                mDeferredBlocks[coord] = pending = new();

            pending.Add((new Vector3i(x, y, z), type, metadata));
            mDeferredBlockCount++;
            return;
        }

        ApplyBlockChange(x, y, z, type, metadata);
    }

    private void OnChunkIntegrated(ChunkCoord coord)
    {
        if (!mDeferredBlocks.Remove(coord, out var pending))
            return;

        mDeferredBlockCount -= pending.Count;

        // Replayed in arrival order, so the last write per position wins
        foreach (var (pos, type, meta) in pending)
            ApplyBlockChange(pos.X, pos.Y, pos.Z, type, meta);
    }

    /// <summary>SetBlockFromServer, since the server already ran placement rules and ticks; lighting is recomputed here</summary>
    private void ApplyBlockChange(int x, int y, int z, BlockType type, byte metadata) =>
        mWorld.SetBlockFromServer(x, y, z, type, metadata);

    private void ClearRemotePlayers()
    {
        mRemotePlayers.Clear();
        mRemoteMobs.Clear();

        // A new server knows nothing yet, so the next session resends both
        mLastSentSlot = -1;
        mWasSneakLastSent = false;
    }

    private void RenderMultiplayerOverlays(float dt)
    {
        bool showUi = !mRenderer.HideUi || mChatScreen.IsOpen;
        if (showUi)
        {
            mChatScreen.Render(dt);
        }

        if (mNetwork == null)
            return;

        NameTagRenderer.Render(mRemotePlayers.Values, mPlayer.Camera,
                               new Vector2(mWindow.Size.X, mWindow.Size.Y));

        if (showUi && IsKeyDown(SilkKey.Tab))
        {
            PlayerListOverlay.Render(PlayerName, mRemotePlayers.Values.Select(p => p.Name));
        }
    }

    private void OnChatMessage(NetStream r) => mChatScreen.AddMessage(r.ReadString());

    public ClientWindows Windows { get; } = new();

    public bool IsMultiplayer => mNetwork != null;

    internal ClientNetwork? Network => mNetwork;

    private void OnOpenWindow(NetStream r)
    {
        byte id = r.ReadByte();
        var kind = (WindowKind)r.ReadByte();
        string title = r.ReadString();
        r.ReadByte(); // container slot count, which WindowLayout already knows

        Windows.OnOpenWindow(id, kind, title);
        OpenScreenFor(kind);
    }

    private void OnWindowItems(NetStream r)
    {
        byte id = r.ReadByte();
        int count = r.ReadShort();

        var slots = new ItemStack?[count];
        for (int i = 0; i < count; i++)
        {
            slots[i] = r.ReadItem();
        }

        Windows.OnWindowItems(id, slots);

        if (id == Windows.CurrentId)
        {
            MirrorInventory(slots);
        }

        // Window 0 is the only snapshot with armour, and it arrives even while another window is open
        if (id == 0 && mInventory is { } inv && slots.Length >= WindowLayout.ARMOR_FIRST + 4)
        {
            for (int a = 0; a < 4; a++)
            {
                inv.SetArmorSlot((ArmorSlot)a, slots[WindowLayout.ARMOR_FIRST + a]);
            }
        }
    }

    private void OnSetSlot(NetStream r)
    {
        byte id = r.ReadByte();
        short slot = r.ReadShort();
        Windows.OnSetSlot(id, slot, r.ReadItem());
    }

    private void OnProgressBar(NetStream r)
    {
        byte id = r.ReadByte();
        short bar = r.ReadShort();
        Windows.OnProgressBar(id, bar, r.ReadShort());
    }

    private void MirrorInventory(ItemStack?[] slots)
    {
        if (mInventory is not { } inv)
            return;

        for (int i = 0; i < slots.Length; i++)
        {
            int index = WindowLayout.ToInventoryIndex(Windows.CurrentKind, i);
            if (index >= 0)
            {
                inv.SetSlot(index, slots[i]);
            }
        }
    }

    private void OpenScreenFor(WindowKind kind)
    {
        EnterMenuState(kind switch
        {
            WindowKind.Chest => GameState.Chest,
            WindowKind.DoubleChest => GameState.DoubleChest,
            WindowKind.Dispenser => GameState.Dispenser,
            WindowKind.Furnace => GameState.Furnace,
            WindowKind.Workbench => GameState.Crafting,
            _ => CurrentState,
        });
    }

    internal void CloseServerWindow()
    {
        if (mNetwork != null && Windows.IsOpen)
        {
            Windows.SendClose(mNetwork);
        }
    }

    private void SendChatMessage(string text) =>
        mNetwork?.Send(PacketId.ChatMessage, w => w.WriteString(text));
}
