
using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Terrain;

namespace DCI.Server;

public sealed partial class DCIServer
{
    private readonly Dictionary<byte, WindowSession> mWindows = new();
    private byte mLastWindowId;

    internal void OpenWindow(ServerPlayer player, WindowKind kind, Vector3i pos, string title, Entity? anchor = null)
    {
        byte id = AllocateWindowId();

        var session = new WindowSession()
        {
            Id = id,
            Kind = kind,
            BlockPosition = pos,
            Viewer = player,
            Workbench = kind == WindowKind.Workbench ? new CraftingGrid(3, 3) : null,
        };

        session.Anchor = anchor;
        
        mWindows[id] = session;
        player.OpenWindowId = id;

        SendTo(player, PacketId.OpenWindow, w =>
        {
            w.WriteByte(id);
            w.WriteByte((byte)kind);
            w.WriteString(title);
            w.WriteByte((byte)WindowLayout.ContainerSlotCount(kind));
        });

        SendSnapshot(session);
    }

    /// <summary>True if the clicked block is a container and a window opened, so the placement that brought us here must not happen.</summary>
    internal bool TryOpenContainer(ServerPlayer player, Vector3i pos)
    {
        var (kind, title) = ActiveWorld.GetBlock(pos) switch
        {
            BlockType.Chest => (WindowKind.Chest, "Chest"),
            BlockType.DoubleChest => (WindowKind.DoubleChest, "Large Chest"),
            BlockType.Dispenser => (WindowKind.Dispenser, "Dispenser"),
            BlockType.Furnace or BlockType.FurnaceLit => (WindowKind.Furnace, "Furnace"),
            BlockType.WorkBench => (WindowKind.Workbench, "Crafting"),
            _ => (default(WindowKind), ""),
        };

        if (title.Length == 0)
            return false;

        OpenWindow(player, kind, pos, title);
        if (kind is WindowKind.Chest or WindowKind.DoubleChest)
        {
            BroadcastEffect(pos, EffectId.ChestSound, 1);
        }
        return true;
    }

    private void HandleWindowClick(ServerPlayer player, NetStream r)
    {
        byte windowId = r.ReadByte();
        short slot = r.ReadShort();
        bool rightClick = r.ReadByte() != 0;
        r.ReadShort(); // action number, unused
        byte mode = r.ReadByte();
        bool shift = mode == ClientWindows.MODE_SHIFT;
        r.ReadItem(); // the client's idea of the slot; not trusted

        var session = SessionFor(player, windowId);
        if (session == null)
            return;

        // Containers must still be in reach for every click, not just when opened
        if (!WithinContainerReach(player, session))
        {
            SendTo(player, PacketId.CloseWindow, w => w.WriteByte(windowId));
            CloseWindow(player, windowId);
            return;
        }

        if (mode >= ClientWindows.MODE_GATHER)
        {
            HandleWindowExtra(player, session, slot, mode);
            return;
        }

        // Shift wins over the button: shift right click is a move, not a half take
        var click = (rightClick, shift) switch
        {
            (_, true) => ClickType.ShiftLeftClick,
            (true, false) => ClickType.RightClick,
            (false, false) => ClickType.LeftClick,
        };

        // The result slot takes only, using up the ingredients
        if (slot == WindowLayout.ResultSlot(session.Kind) && session.Grid is { } grid)
        {
            TakeCraftResult(player, session, grid, shift);
        }
        else
        {
            var slots = session.BuildComposite(ActiveWorld);
            player.Cursor = InventoryClick.Apply(slots, slot, click, player.Cursor, session.Kind);
            session.WriteBack(ActiveWorld, slots);
        }

        BroadcastSnapshot(session);
        SendCursor(player);
    }

    private void HandleWindowExtra(ServerPlayer player, WindowSession session, short slot, byte mode)
    {
        var slots = session.BuildComposite(ActiveWorld);
        if (mode == ClientWindows.MODE_GATHER)
        {
            player.Cursor = InventoryClick.Gather(slots, player.Cursor, session.Kind);
        }
        else
        {
            InventoryClick.SwapWithHotbar(slots, slot, mode - ClientWindows.MODE_HOTBAR_BASE, session.Kind);
        }

        session.WriteBack(ActiveWorld, slots);
        BroadcastSnapshot(session);
        SendCursor(player);
    }

    private void HandleWindowDrag(ServerPlayer player, NetStream r)
    {
        byte windowId = r.ReadByte();
        bool rightButton = r.ReadByte() != 0;
        short count = r.ReadShort();

        // Read every index even if we then ignore them: the stream has no length prefix to skip by
        var indices = new List<int>();
        for (int i = 0; i < count; i++)
        {
            short index = r.ReadShort();

            if (indices.Count < MAX_DRAG_SLOTS)
            {
                indices.Add(index);
            }
        }

        var session = SessionFor(player, windowId);
        if (session == null)
            return;

        if (!WithinContainerReach(player, session))
        {
            SendTo(player, PacketId.CloseWindow, w => w.WriteByte(windowId));
            CloseWindow(player, windowId);
            return;
        }

        var slots = session.BuildComposite(ActiveWorld);
        player.Cursor = InventoryClick.Drag(slots, indices, rightButton, player.Cursor, session.Kind);
        session.WriteBack(ActiveWorld, slots);

        BroadcastSnapshot(session);
        SendCursor(player);
    }

    private const int MAX_DRAG_SLOTS = 64;

    private const float CONTAINER_REACH = 8f;

    private static bool WithinContainerReach(ServerPlayer player, WindowSession session)
    {
        if (session.Kind is WindowKind.PlayerInventory or WindowKind.Workbench)
            return true;

        var center = session.Anchor?.Position ?? session.BlockPosition.ToVector3() + new Vector3(0.5f, .5f, .5f);
        return (player.Position - center).LengthSquared() <= CONTAINER_REACH * CONTAINER_REACH;
    }

    private void TakeCraftResult(ServerPlayer player, WindowSession session, CraftingGrid grid, bool shift)
    {
        // TakeResult returns null when no recipe matches, so a client can't claim a craft
        if (grid.TakeResult() is not { } crafted)
            return;
        
        foreach (var left in grid.Leftovers)
        {
            if (player.Inventory.AddGetRemainder(left) is { } spill)
            {
                SpawnDrop(player.Position, spill, player, pickupDelay: DroppedItemEntity.THROWN_PICKUP_DELAY);
            }
        }
        
        if (shift || player.Cursor != null)
        {
            if (player.Inventory.AddGetRemainder(crafted) is { } leftover)
            {
                SpawnDrop(player.Position, leftover, player, pickupDelay: DroppedItemEntity.THROWN_PICKUP_DELAY);
                return;
            }

            // Shift keeps crafting until the ingredients run out; the cap only guards a runaway loop
            for (int i = 0; shift && i < 576 && grid.Result.HasValue; i++)
            {
                if (grid.TakeResult() is not { } more)
                    break;
                
                foreach (var left in grid.Leftovers)
                {
                    if (player.Inventory.AddGetRemainder(left) is { } spill)
                    {
                        SpawnDrop(player.Position, spill, player, pickupDelay: DroppedItemEntity.THROWN_PICKUP_DELAY);
                    }
                }

                if (player.Inventory.AddGetRemainder(more) is { } rest)
                {
                    SpawnDrop(player.Position, rest, player, pickupDelay: DroppedItemEntity.THROWN_PICKUP_DELAY);
                    break;
                }
            }
        }
        else
        {
            player.Cursor = crafted;
        }
    }

    private void HandleCloseWindow(ServerPlayer player, NetStream r)
    {
        byte id = r.ReadByte();
        CloseWindow(player, id);
    }

    internal void CloseWindow(ServerPlayer player, byte id)
    {
        if (player.Cursor is { } held)
        {
            SpawnDrop(player.Position, held, player, pickupDelay: DroppedItemEntity.THROWN_PICKUP_DELAY);
            player.Cursor = null;
            SendCursor(player);
        }

        if (mWindows.TryGetValue(id, out var session) && session.Grid is { } grid)
        {
            foreach (var stack in grid.Slots)
            {
                if (stack is { } s && player.Inventory.AddGetRemainder(s) is { } leftover)
                {
                    SpawnDrop(player.Position, leftover, player, pickupDelay: DroppedItemEntity.THROWN_PICKUP_DELAY);
                }
            }

            for (int i = 0; i < grid.Slots.Length; i++)
            {
                grid.SetSlot(i, null);
            }
        }

        // Only from the player's own dimension: one leaving the server can close a window while another is active
        if (session is { Kind: WindowKind.Chest or WindowKind.DoubleChest } && session.Viewer.Dim == mActive.Id)
        {
            BroadcastEffect(session.BlockPosition, EffectId.ChestSound, 0);
        }

        if (id != 0)
        {
            mWindows.Remove(id);
        }

        player.OpenWindowId = 0;

        // Window 0 is what's open once this one isn't, and the client cleared its mirror on close
        SendInventory(player);
    }

    /// <summary>Window 0 is the player's own inventory, always open and never in the dictionary.</summary>
    private WindowSession? SessionFor(ServerPlayer player, byte windowId)
    {
        if (windowId == 0)
            return player.InventoryWindow;

        var session = mWindows.GetValueOrDefault(windowId);
        return session?.Viewer == player ? session : null; // never let one player drive another's
    }

    private void SendSnapshot(WindowSession session)
    {
        var slots = session.BuildComposite(ActiveWorld);

        SendTo(session.Viewer, PacketId.WindowItems, w =>
        {
            w.WriteByte(session.Id);
            w.WriteShort((short)slots.Length);
            foreach (var s in slots)
            {
                w.WriteItem(s);
            }
        });
    }

    private void BroadcastSnapshot(WindowSession session)
    {
        if (session.Kind is WindowKind.PlayerInventory or WindowKind.Workbench)
        {
            SendSnapshot(session);
            return;
        }

        SendSnapshot(session);

        foreach (var other in mWindows.Values)
        {
            if (other != session && other.BlockPosition == session.BlockPosition && other.Kind == session.Kind
                && other.Viewer.Dim == session.Viewer.Dim)
            {
                SendSnapshot(other);
            }
        }
    }

    private void SendCursor(ServerPlayer player) =>
        SendTo(player, PacketId.SetSlot, w =>
        {
            w.WriteByte(ClientWindows.CURSOR_WINDOW);
            w.WriteShort(ClientWindows.CURSOR_SLOT);
            w.WriteItem(player.Cursor);
        });

    internal void SendInventory(ServerPlayer player) => SendSnapshot(player.InventoryWindow);

    internal void BroadcastHeldItem(ServerPlayer player) =>
        BroadcastExcept(player, PacketId.EntityEquipment, w => WriteHeldItem(w, player));

    internal void SendHeldItem(ServerPlayer to, ServerPlayer subject) =>
        SendTo(to, PacketId.EntityEquipment, w => WriteHeldItem(w, subject));

    private static void WriteHeldItem(NetStream w, ServerPlayer player)
    {
        int slot = PlayerInventory.HOTBAR_START + Math.Clamp((int)player.HeldSlot, 0, PlayerInventory.HOTBAR_SLOTS - 1);
        var held = player.Inventory.GetSlot(slot);

        w.WriteInt(player.EntityId);
        w.WriteShort(0); // slot 0 = held
        w.WriteShort(EquipmentId(held));
    }

    /// <summary>Blocks keep their id, items start at 256, nothing is negative 1</summary>
    private static short EquipmentId(ItemStack? stack) =>
        stack is { } s ? (s.IsBlock ? (short)s.Block : (short)(256 + (int)s.Item)) : (short)-1;

    private void BroadcastItemBreak(ServerPlayer player, ItemStack broken)
    {
        var at = player.Position + new Vector3(0f, 1.3f, 0f);
        BroadcastEffect(new Vector3i((int)MathF.Floor(at.X), (int)MathF.Floor(at.Y), (int)MathF.Floor(at.Z)), EffectId.ItemBreak, (int)broken.Item);
    }

    /// <summary>Equipment slots 1 to 4 are boots up to helmet, the reverse of ArmorSlot</summary>
    private static short EquipmentSlotOf(ArmorSlot slot) => (short)(4 - (int)slot);

    private static void WriteArmor(NetStream w, ServerPlayer player, ArmorSlot slot)
    {
        w.WriteInt(player.EntityId);
        w.WriteShort(EquipmentSlotOf(slot));
        w.WriteShort(EquipmentId(player.Inventory.GetArmorSlot(slot)));
    }

    private void BroadcastArmorChanges()
    {
        foreach (var player in mPlayers)
        {
            for (int i = 0; i < 4; i++)
            {
                var slot = (ArmorSlot)i; // its own variable, since the lambda below captures it
                short now = EquipmentId(player.Inventory.GetArmorSlot(slot));
                if (now == player.SentArmor[i])
                    continue;

                player.SentArmor[i] = now;
                BroadcastExcept(player, PacketId.EntityEquipment, w => WriteArmor(w, player, slot));
            }
        }
    }

    private void BroadcastStuckArrowChanges()
    {
        foreach (var player in mPlayers)
        {
            int now = Math.Min(player.Entity.StuckArrows, byte.MaxValue);
            if (now == player.SentStuckArrows)
                continue;

            player.SentStuckArrows = now;
            Broadcast(PacketId.EntityMetadata, w => WriteStuckArrows(w, player, now));
        }
    }

    internal void SendStuckArrows(ServerPlayer to, ServerPlayer subject)
    {
        if (subject.SentStuckArrows > 0)
        {
            SendTo(to, PacketId.EntityMetadata, w => WriteStuckArrows(w, subject, subject.SentStuckArrows));
        }
    }

    private static void WriteStuckArrows(NetStream w, ServerPlayer subject, int count)
    {
        w.WriteInt(subject.EntityId);
        w.WriteByte(EntityVariant.STUCK_ARROWS_INDEX);
        w.WriteByte((byte)count);
        w.WriteByte(0x7F);
    }

    internal void SendArmor(ServerPlayer to, ServerPlayer subject)
    {
        foreach (var slot in Enum.GetValues<ArmorSlot>())
        {
            SendTo(to, PacketId.EntityEquipment, w => WriteArmor(w, subject, slot));
        }
    }

    private byte AllocateWindowId()
    {
        for (int i = 0; i < 127; i++)
        {
            mLastWindowId = (byte)(mLastWindowId % 127 + 1);
            if (!mWindows.ContainsKey(mLastWindowId))
                return mLastWindowId;
        }

        return 1; // 127 windows open at once isn't a real case
    }

    internal void CloseWindowsAt(Vector3i pos)
    {
        foreach (var (id, session) in mWindows.Where(kv => kv.Value.BlockPosition == pos && kv.Value.Viewer.Dim == mActive.Id).ToList())
        {
            SendTo(session.Viewer, PacketId.CloseWindow, w => w.WriteByte(id));
            CloseWindow(session.Viewer, id);
        }
    }

    internal void CloseAllWindows(ServerPlayer player)
    {
        foreach (var id in mWindows.Where(kv => kv.Value.Viewer == player).Select(kv => kv.Key).ToList())
        {
            CloseWindow(player, id);
        }
    }
}
