using DCI.BlockEntities;
using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Terrain;
using DCI.Terrain.Infinite;

namespace DCI.Server;

/// <summary>One player's view of one container; several can share a chest, so an accepted click resends to every viewer</summary>
public sealed class WindowSession
{
    public byte Id;
    public WindowKind Kind;
    public Vector3i BlockPosition;
    public ServerPlayer Viewer = null!;

    public CraftingGrid? Workbench;

    public Entity? Anchor;

    public CraftingGrid? Grid => Kind switch
    {
        WindowKind.Workbench => Workbench,
        WindowKind.PlayerInventory => Viewer.InventoryGrid,
        _ => null,
    };

    public ItemStack?[] BuildComposite(World world)
    {
        var slots = new ItemStack?[WindowLayout.TotalSlots(Kind)];
        int n = WindowLayout.ContainerSlotCount(Kind);

        ReadContainer(world, slots, n);

        for (int i = 0; i < PlayerInventory.MAIN_SLOTS; i++)
        {
            slots[n + i] = Viewer.Inventory.GetSlot(i);
        }

        for (int i = 0; i < PlayerInventory.HOTBAR_SLOTS; i++)
        {
            slots[n + PlayerInventory.MAIN_SLOTS + i] =
                Viewer.Inventory.GetSlot(PlayerInventory.HOTBAR_START + i);
        }

        return slots;
    }

    public void WriteBack(World world, ItemStack?[] slots)
    {
        int n = WindowLayout.ContainerSlotCount(Kind);

        WriteContainer(world, slots, n);

        for (int i = 0; i < PlayerInventory.MAIN_SLOTS; i++)
        {
            Viewer.Inventory.SetSlot(i, slots[n + i]);
        }

        for (int i = 0; i < PlayerInventory.HOTBAR_SLOTS; i++)
        {
            Viewer.Inventory.SetSlot(PlayerInventory.HOTBAR_START + i,
                slots[n + PlayerInventory.MAIN_SLOTS + i]);
        }
    }

    private void ReadContainer(World world, ItemStack?[] slots, int count)
    {
        switch (Kind)
        {
            case WindowKind.Chest:
            {
                var chest = BlockEntityManager.GetOrCreateChest(BlockPosition);
                DungeonLoot.FillIfNeeded(world, BlockPosition, chest);
                for (int i = 0; i < count; i++)
                {
                    slots[i] = chest.GetSlot(i);
                }
                break;
            }

            case WindowKind.DoubleChest:
            {
                var chest = BlockEntityManager.GetOrCreateDoubleChest(BlockPosition);
                for (int i = 0; i < count; i++)
                {
                    slots[i] = chest.GetSlot(i);
                }
                break;
            }
            
            case WindowKind.Dispenser:
            {
                var dispenser = BlockEntityManager.GetOrCreateDispenser(BlockPosition);
                for (int i = 0; i < count; i++)
                {
                    slots[i] = dispenser.GetSlot(i);
                }
                break;
            }

            case WindowKind.Furnace:
            {
                var furnace = BlockEntityManager.GetOrCreateFurnace(BlockPosition);
                slots[0] = furnace.InputSlot;
                slots[1] = furnace.FuelSlot;
                slots[2] = furnace.OutputSlot;
                break;
            }

            case WindowKind.Workbench:
            case WindowKind.PlayerInventory:
            {
                var grid = Grid!;
                slots[0] = grid.Result; // result first, see WindowLayout
                for (int i = 0; i < grid.Slots.Length; i++)
                {
                    slots[1 + i] = grid.Slots[i];
                }

                if (Kind == WindowKind.PlayerInventory)
                {
                    for (int a = 0; a < 4; a++)
                    {
                        slots[WindowLayout.ARMOR_FIRST + a] = Viewer.Inventory.GetArmorSlot((ArmorSlot)a);
                    }
                }

                break;
            }
        }
    }

    private void WriteContainer(World world, ItemStack?[] slots, int count)
    {
        switch (Kind)
        {
            case WindowKind.Chest:
            {
                var chest = BlockEntityManager.GetOrCreateChest(BlockPosition);
                for (int i = 0; i < count; i++)
                {
                    chest.SetSlot(i, slots[i]);
                }
                break;
            }

            case WindowKind.DoubleChest:
            {
                var chest = BlockEntityManager.GetOrCreateDoubleChest(BlockPosition);
                for (int i = 0; i < count; i++)
                {
                    chest.SetSlot(i, slots[i]);
                }
                break;
            }

            case WindowKind.Furnace:
            {
                var furnace = BlockEntityManager.GetOrCreateFurnace(BlockPosition);
                furnace.InputSlot = slots[0];
                furnace.FuelSlot = slots[1];
                furnace.OutputSlot = slots[2];
                break;
            }

            case WindowKind.Workbench:
            case WindowKind.PlayerInventory:
            {
                // Slot 0 is the computed result, never written back from a click
                var grid = Grid!;
                for (int i = 0; i < grid.Slots.Length; i++)
                {
                    grid.SetSlot(i, slots[1 + i]);
                }

                if (Kind == WindowKind.PlayerInventory)
                {
                    for (int a = 0; a < 4; a++)
                    {
                        Viewer.Inventory.SetArmorSlot((ArmorSlot)a, slots[WindowLayout.ARMOR_FIRST + a]);
                    }
                }

                break;
            }
        }
    }
}