using System.Linq;
using DCI.GameEntity;
using DCI.Items;
using DCI.Terrain.Blocks;

namespace DCI.Net;

public enum ClickType : byte
{
    LeftClick,
    RightClick,
    ShiftLeftClick,
    ShiftRightClick
}

/// <summary>Inventory click rules shared by client and server, so both ends agree.</summary>
public static class InventoryClick
{
    /// <summary>Applies a click: cursor is the stack on the mouse, slots changes in place; returns the new cursor.</summary>
    public static ItemStack? Apply(ItemStack?[] slots, int index, ClickType click, ItemStack? cursor, WindowKind kind)
    {
        if (index < 0 || index >= slots.Length)
            return cursor;

        bool shift = click is ClickType.ShiftLeftClick or ClickType.ShiftRightClick;

        if (!shift && WindowLayout.IsReadOnly(kind, index))
            return TakeFromReadOnly(slots, index, cursor);

        if (!shift && WindowLayout.IsArmorSlot(kind, index))
            return ArmorSlotClick(slots, index, cursor, kind);

        return click switch
        {
            ClickType.LeftClick => LeftClick(slots, index, cursor),
            ClickType.RightClick => RightClick(slots, index, cursor),
            _ => ShiftClick(slots, index, cursor, kind),
        };
    }

    private static ItemStack? TakeFromReadOnly(ItemStack?[] slots, int index, ItemStack? cursor)
    {
        if (slots[index] is not { } slot)
            return cursor;

        if (cursor is not { } held)
        {
            slots[index] = null;
            return slot;
        }

        if (!SameItem(slot, held))
            return cursor;

        int take = Math.Min(MaxStackSize(held) - held.Count, slot.Count);
        slots[index] = slot.Count > take ? slot.WithCount(slot.Count - take) : null;
        return held.WithCount(held.Count + take);
    }

    /// <summary>Spreads the cursor over indices: left drag splits evenly, right drag puts one in each.</summary>
    public static ItemStack? Drag(ItemStack?[] slots, IReadOnlyList<int> indices, bool rightButton, ItemStack? cursor,
        WindowKind kind)
    {
        if (cursor is not { } held)
            return null;

        var targets = new List<int>();

        foreach (int i in indices)
        {
            if (i < 0 || i >= slots.Length || targets.Contains(i) || WindowLayout.IsReadOnly(kind, i) ||
                WindowLayout.IsArmorSlot(kind, i))
                continue;

            if (slots[i] is not { } existing || (SameItem(existing, held) && existing.Count < MaxStackSize(existing)))
            {
                targets.Add(i);
            }
        }

        if (targets.Count == 0)
            return cursor;

        int per = rightButton ? 1 : Math.Max(1, held.Count / targets.Count);
        int remaining = held.Count;
        int max = MaxStackSize(held);

        foreach (int i in targets)
        {
            if (remaining <= 0)
                break;

            int have = slots[i]?.Count ?? 0;
            int add = Math.Min(Math.Min(per, remaining), max - have);
            slots[i] = held.WithCount(have + add);
            remaining -= add;
        }

        return remaining > 0 ? held.WithCount(remaining) : null;
    }

    public static ItemStack? Gather(ItemStack?[] slots, ItemStack? cursor, WindowKind kind)
    {
        if (cursor is not { } held)
            return cursor;

        int max = MaxStackSize(held);

        for (int i = 0; i < slots.Length && held.Count < max; i++)
        {
            if (WindowLayout.IsReadOnly(kind, i) || WindowLayout.IsArmorSlot(kind, i) || slots[i] is not { } slot ||
                !SameItem(slot, held))
                continue;

            int take = Math.Min(slot.Count, max - held.Count);
            held = held.WithCount(held.Count + take);
            slots[i] = slot.Count > take ? slot.WithCount(slot.Count - take) : null;
        }

        return held;
    }

    public static void SwapWithHotbar(ItemStack?[] slots, int index, int hotbarSlot, WindowKind kind)
    {
        int target = slots.Length - PlayerInventory.HOTBAR_SLOTS + hotbarSlot;

        if (index < 0 || index >= slots.Length || hotbarSlot < 0 || hotbarSlot >= PlayerInventory.HOTBAR_SLOTS ||
            index == target || WindowLayout.IsReadOnly(kind, index))
            return;

        if (WindowLayout.IsArmorSlot(kind, index) && slots[target] is { } fromHotbar &&
            (fromHotbar.Count != 1 || !WindowLayout.Accepts(kind, index, fromHotbar)))
            return;

        (slots[index], slots[target]) = (slots[target], slots[index]);
    }

    private static ItemStack? LeftClick(ItemStack?[] slots, int index, ItemStack? cursor)
    {
        var slot = slots[index];

        if (cursor is not { } held)
        {
            slots[index] = null;
            return slot;
        }

        if (slot is not { } target)
        {
            slots[index] = held;
            return null;
        }

        if (!SameItem(target, held))
        {
            slots[index] = held;
            return target;
        }

        int room = MaxStackSize(target) - target.Count;
        if (room <= 0)
            return cursor;

        int moved = Math.Min(room, held.Count);
        slots[index] = target.WithCount(target.Count + moved);

        return held.Count > moved ? held.WithCount(held.Count - moved) : null;
    }

    private static ItemStack? RightClick(ItemStack?[] slots, int index, ItemStack? cursor)
    {
        var slot = slots[index];

        if (cursor is not { } held)
        {
            if (slot is not { } target)
                return null;

            // Take the larger half, so right clicking a single item picks it up
            int half = (target.Count + 1) / 2;
            slots[index] = target.Count > half ? target.WithCount(target.Count - half) : null;
            return target.WithCount(half);
        }

        if (slot is not { } existing)
        {
            slots[index] = held.WithCount(1);
            return Shrink(held);
        }

        if (!SameItem(existing, held))
        {
            slots[index] = held;
            return existing;
        }

        if (existing.Count >= MaxStackSize(existing))
            return cursor;

        slots[index] = existing.WithCount(existing.Count + 1);
        return Shrink(held);
    }

    /// <summary>Shift click: container to inventory and back, or between main inventory and hotbar where the window can't take it.</summary>
    private static ItemStack? ShiftClick(ItemStack?[] slots, int index, ItemStack? cursor, WindowKind kind)
    {
        if (slots[index] is not { } moving)
            return cursor;

        if (kind == WindowKind.PlayerInventory && index >= WindowLayout.ContainerSlotCount(kind) &&
            ArmorTarget(moving) is int armor && slots[armor] is null)
        {
            slots[armor] = moving.WithCount(1);
            slots[index] = Shrink(moving);
            return cursor;
        }

        int remaining = moving.Count;
        int max = MaxStackSize(moving);
        var destinations = Destinations(index, moving, kind).Where(i => i != index && !WindowLayout.IsReadOnly(kind, i))
            .ToList();

        // Pass 0 tops up existing stacks, pass 1 fills empty slots, so one item doesn't scatter
        for (int pass = 0; pass < 2 && remaining > 0; pass++)
        {
            foreach (int i in destinations)
            {
                if (remaining <= 0)
                    break;

                if (pass == 0)
                {
                    if (slots[i] is not { } target || !SameItem(target, moving))
                        continue;

                    int room = max - target.Count;
                    if (room <= 0)
                        continue;

                    int move = Math.Min(room, remaining);
                    slots[i] = target.WithCount(target.Count + move);
                    remaining -= move;
                }
                else
                {
                    if (slots[i] != null)
                        continue;

                    int move = Math.Min(max, remaining);
                    slots[i] = moving.WithCount(move);
                    remaining -= move;
                }
            }
        }

        slots[index] = remaining > 0 ? moving.WithCount(remaining) : null;
        return cursor;
    }

    private static IEnumerable<int> Destinations(int index, ItemStack moving, WindowKind kind)
    {
        int n = WindowLayout.ContainerSlotCount(kind);
        int mainEnd = n + PlayerInventory.MAIN_SLOTS;
        int end = mainEnd + PlayerInventory.HOTBAR_SLOTS;

        if (index < n)
            return Enumerable.Range(n, end - n);

        switch (kind)
        {
            case WindowKind.Chest:
            case WindowKind.DoubleChest:
            case WindowKind.Dispenser:
                return Enumerable.Range(0, n);
            case WindowKind.Furnace when SmeltRegistry.FindMatch(moving) != null:
                return new[] { 0 };
            case WindowKind.Furnace when SmeltRegistry.GetFuelValue(moving) > 0:
                return new[] { 1 };
        }

        return index < mainEnd ? Enumerable.Range(mainEnd, end - mainEnd) : Enumerable.Range(n, mainEnd - n);
    }

    /// <summary>The armour slot this stack is worn in; pumpkins are left out so a stack of them still shift clicks normally.</summary>
    private static int? ArmorTarget(ItemStack s) =>
        !s.IsBlock && ItemRegistry.Get(s.Item).ArmorSlot is { } slot ? WindowLayout.ARMOR_FIRST + (int)slot : null;

    private static ItemStack? Shrink(ItemStack s) => s.Count > 1 ? s.WithCount(s.Count - 1) : null;

    /// <summary>ItemStack equality: wool colour, wood species and each map stay separate stacks</summary>
    public static bool SameItem(ItemStack a, ItemStack b) => a.Equals(b);

    public static int MaxStackSize(ItemStack s) =>
        s.IsBlock ? BlockRegistry.Get(s.Block).MaxStackSize : ItemRegistry.Get(s.Item).MaxStackSize;

    private static ItemStack? ArmorSlotClick(ItemStack?[] slots, int index, ItemStack? cursor, WindowKind kind)
    {
        var worn = slots[index];

        if (cursor is not { } held)
        {
            slots[index] = null;
            return worn;
        }

        if (!WindowLayout.Accepts(kind, index, held))
            return cursor;

        if (worn is null)
        {
            slots[index] = held.WithCount(1);
            return Shrink(held);
        }

        // A stack can't swap, or its remainder would have nowhere to go
        if (held.Count != 1)
            return cursor;

        slots[index] = held;
        return worn;
    }
}
