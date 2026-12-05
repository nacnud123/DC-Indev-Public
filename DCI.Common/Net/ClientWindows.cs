using DCI.Items;

namespace DCI.Net;

/// <summary>The client's copy of the open window; a click is a request, and the next snapshot is the answer.</summary>
public sealed class ClientWindows
{
    public byte CurrentId { get; private set; }
    public WindowKind CurrentKind { get; private set; }
    public string Title { get; private set; } = "";
    public ItemStack?[] Slots { get; private set; } = Array.Empty<ItemStack?>();
    public ItemStack? Cursor { get; private set; }

    public bool IsOpen => Slots.Length > 0;

    public short CookProgress { get; private set; }
    public short BurnTime { get; private set; }
    public short BurnMax { get; private set; }

    public const short BAR_COOK = 0;
    public const short BAR_BURN = 1;
    public const short BAR_BURN_MAX = 2;

    public void OnProgressBar(byte id, short bar, short value)
    {
        if (id != CurrentId)
            return;

        switch (bar)
        {
            case BAR_COOK: CookProgress = value; break;
            case BAR_BURN: BurnTime = value; break;
            case BAR_BURN_MAX: BurnMax = value; break;
        }
    }

    public void OnOpenWindow(byte id, WindowKind kind, string title)
    {
        CurrentId = id;
        CurrentKind = kind;
        Title = title;

        // Sized now so a screen opened before the first snapshot renders empty rather than throwing
        Slots = new ItemStack?[WindowLayout.TotalSlots(kind)];
    }

    public void OnWindowItems(byte id, ItemStack?[] slots)
    {
        if (id != CurrentId)
            return; // a stale snapshot for a window we already closed

        Slots = slots;
    }

    /// <summary>Only used for the cursor (window 255, slot negative 1); contents arrive as whole snapshots.</summary>
    public void OnSetSlot(byte id, short slot, ItemStack? stack)
    {
        if (id == CURSOR_WINDOW && slot == CURSOR_SLOT)
            Cursor = stack;
    }

    public void Close()
    {
        Slots = Array.Empty<ItemStack?>();
        Cursor = null;
        CurrentId = 0;
        CurrentKind = WindowKind.PlayerInventory;
        CookProgress = BurnTime = BurnMax = 0;
    }

    public ItemStack? SlotAt(int index) =>
        index >= 0 && index < Slots.Length ? Slots[index] : null;

    /// <summary>The trailing byte is a shift flag widened into a mode: 0 plain, 1 shift, 2 gather, 3+n swap with hotbar slot n</summary>
    public const byte MODE_PLAIN = 0, MODE_SHIFT = 1, MODE_GATHER = 2, MODE_HOTBAR_BASE = 3;

    /// <summary>Asks the server to apply a click. Nothing changes here until the snapshot comes back.</summary>
    public void SendClick(int slot, ClickType click, ClientNetwork network) =>
        WriteClick(slot, click == ClickType.RightClick,
            click is ClickType.ShiftLeftClick or ClickType.ShiftRightClick ? MODE_SHIFT : MODE_PLAIN, network);

    public void SendGather(int slot, ClientNetwork network) => WriteClick(slot, false, MODE_GATHER, network);

    public void SendHotbarSwap(int slot, int hotbarSlot, ClientNetwork network) =>
        WriteClick(slot, false, (byte)(MODE_HOTBAR_BASE + hotbarSlot), network);

    public void SendDrag(IReadOnlyList<int> slots, bool rightButton, ClientNetwork network) =>
        network.Send(PacketId.WindowDrag, w =>
        {
            w.WriteByte(CurrentId);
            w.WriteByte(rightButton ? (byte)1 : (byte)0);
            w.WriteShort((short)slots.Count);

            foreach (int slot in slots)
            {
                w.WriteShort((short)slot);
            }
        });

    private void WriteClick(int slot, bool rightButton, byte mode, ClientNetwork network) =>
        network.Send(PacketId.WindowClick, w =>
        {
            w.WriteByte(CurrentId);
            w.WriteShort((short)slot);
            w.WriteByte(rightButton ? (byte)1 : (byte)0);
            w.WriteShort(0); // action number, unused
            w.WriteByte(mode);
            w.WriteItem(SlotAt(slot));
        });

    public void SendClose(ClientNetwork network)
    {
        network.Send(PacketId.CloseWindow, w => w.WriteByte(CurrentId));
        Close();
    }

    public const byte CURSOR_WINDOW = 255;
    public const short CURSOR_SLOT = -1;
}
