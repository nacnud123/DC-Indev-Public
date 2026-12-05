using DCI.GameEntity;
using DCI.Items;
using DCI.Terrain;

namespace DCI.Net;

public enum WindowKind : byte
{
    PlayerInventory = 0,
    Chest = 1,
    Workbench = 2,
    Furnace = 3,
    DoubleChest = 4,
    Dispenser = 5,
}

/// <summary>The single definition of a window's slot order (container, main inventory, hotbar) for client and server.</summary>
public static class WindowLayout
{
    public const int ARMOR_FIRST = 5;

    public static int ContainerSlotCount(WindowKind kind) => kind switch
    {
        WindowKind.PlayerInventory => 1 + 4 + 4, // result + 2x2 grid + armour
        WindowKind.Chest => 27,
        WindowKind.DoubleChest => 54,
        WindowKind.Workbench => 1 + 9, // result + 3x3 grid
        WindowKind.Furnace => 3, // input, fuel, output
        WindowKind.Dispenser => 9,
        _ => 0,
    };

    public static int TotalSlots(WindowKind kind) =>
        ContainerSlotCount(kind) + PlayerInventory.MAIN_SLOTS + PlayerInventory.HOTBAR_SLOTS;

    public static bool IsContainerSlot(WindowKind kind, int index) =>
        index >= 0 && index < ContainerSlotCount(kind);

    public static int ResultSlot(WindowKind kind) =>
        kind is WindowKind.PlayerInventory or WindowKind.Workbench ? 0 : -1;

    /// <summary>Take only slots: a crafting result or a furnace output. Every insert path must skip these.</summary>
    public static bool IsReadOnly(WindowKind kind, int index) =>
        (index == 0 && kind is WindowKind.PlayerInventory or WindowKind.Workbench) || (kind == WindowKind.Furnace && index == 2);

    public static int FromInventoryIndex(WindowKind kind, int inventoryIndex)
    {
        int n = ContainerSlotCount(kind);

        if (inventoryIndex >= 0 && inventoryIndex < PlayerInventory.MAIN_SLOTS)
            return n + inventoryIndex;

        int hotbar = inventoryIndex - PlayerInventory.HOTBAR_START;

        return hotbar >= 0 && hotbar < PlayerInventory.HOTBAR_SLOTS
            ? n + PlayerInventory.MAIN_SLOTS + hotbar
            : -1;
    }

    public static bool IsArmorSlot(WindowKind kind, int index) =>
        kind == WindowKind.PlayerInventory && index >= ARMOR_FIRST && index < ARMOR_FIRST + 4;

    public static bool Accepts(WindowKind kind, int index, ItemStack stack) =>
        !IsArmorSlot(kind, index) || FitsArmorSlot(stack, (ArmorSlot)(index - ARMOR_FIRST));

    public static bool FitsArmorSlot(ItemStack stack, ArmorSlot slot) =>
        stack.IsBlock
            ? stack.Block == BlockType.Pumpkin && slot == ArmorSlot.Head
            : ItemRegistry.Get(stack.Item).ArmorSlot == slot;

    public static int ToInventoryIndex(WindowKind kind, int index)
    {
        int n = ContainerSlotCount(kind);
        if (index < n)
            return -1;

        int offset = index - n;

        if (offset < PlayerInventory.MAIN_SLOTS)
            return offset;

        offset -= PlayerInventory.MAIN_SLOTS;

        return offset < PlayerInventory.HOTBAR_SLOTS
            ? PlayerInventory.HOTBAR_START + offset
            : -1;
    }
}
