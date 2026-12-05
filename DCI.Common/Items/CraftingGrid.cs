using DCI.GameEntity;

namespace DCI.Items;

/// <summary>A crafting grid's contents (inventory or workbench), matching a recipe whenever a slot changes.</summary>
public class CraftingGrid
{
    public readonly int Width;
    public readonly int Height;
    public readonly ItemStack?[] Slots;

    public ItemStack? Result { get; private set; }
    
    public List<ItemStack> Leftovers { get; } = new();

    public CraftingGrid(int width, int height)
    {
        Width = width;
        Height = height;
        Slots = new ItemStack?[width * height];
    }

    public ItemStack? GetSlot(int index) => Slots[index];

    public void SetSlot(int index, ItemStack? stack)
    {
        Slots[index] = stack;
        RefreshResult();
    }

    private void RefreshResult()
    {
        Result = CraftingRegistry.FindMatch(Slots, Width, Height)?.Result;
    }

    public ItemStack? TakeResult()
    {
        Leftovers.Clear();
        
        var recipe = CraftingRegistry.FindMatch(Slots, Width, Height);

        if (recipe == null)
            return null;

        var crafted = recipe.Result;

        for (int i = 0; i < Slots.Length; i++)
        {
            if (Slots[i] is not { } s)
                continue;

            Slots[i] = s.Count <= 1 ? null : s.WithCount(s.Count - 1);
            
            if(!s.IsBlock && ItemRegistry.Get(s.Item).CraftingRemainder(s) is { } left)
            {
                Leftovers.Add(left.WithCount(1));
            }
        }

        RefreshResult();
        return crafted;
    }

    public void ReturnItemsTo(PlayerInventory inv)
    {
        for (int i = 0; i < Slots.Length; i++)
        {
            if (Slots[i] == null)
                continue;

            inv.TryAdd(Slots[i]!.Value);
            Slots[i] = null;
        }

        Result = null;
    }
}