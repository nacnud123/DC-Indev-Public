using DCI.Terrain;

namespace DCI.Items;

/// <summary>One furnace recipe: an input stack that smelts into an output stack over a fixed number of ticks.</summary>
public class SmeltRecipe
{
    public ItemStack Input;
    public ItemStack Output;

    public int TicksToSmelt;

    public SmeltRecipe(ItemStack input, ItemStack output, int ticksToSmelt = 200)
    {
        Input        = input;
        Output       = output;
        TicksToSmelt = ticksToSmelt;
    }
}

/// <summary>Smelting recipes and fuel burn times; fuels are keyed by enum name so blocks and items share one table.</summary>
public static class SmeltRegistry
{
    private static readonly List<SmeltRecipe> Recipes = new();
    private static readonly Dictionary<string, int> FuelValues = new();

    static SmeltRegistry()
    {
        RegisterRecipes();
        RegisterFuels();
    }

    public static SmeltRecipe? FindMatch(ItemStack? input)
    {
        if (!input.HasValue) 
            return null;

        foreach (var recipe in Recipes)
        {
            if (recipe.Input == input.Value) 
                return recipe;
        }

        return null;
    }

    public static int GetFuelValue(ItemStack? fuel)
    {
        if (!fuel.HasValue) 
            return 0;
        
        var key = fuel.Value.IsBlock ? fuel.Value.Block.ToString() : fuel.Value.Item.ToString();
        return FuelValues.GetValueOrDefault(key, 0);
    }

    private static void RegisterRecipes()
    {
        ItemStack B(BlockType b) => ItemStack.FromBlock(b);
        ItemStack I(ItemType t)  => ItemStack.FromItem(t);

        Recipes.Add(new SmeltRecipe(B(BlockType.IronOre),     I(ItemType.IronBar)));
        Recipes.Add(new SmeltRecipe(B(BlockType.GoldOre),     I(ItemType.GoldBar)));
        Recipes.Add(new SmeltRecipe(B(BlockType.CoalOre),     I(ItemType.Coal)));
        Recipes.Add(new SmeltRecipe(B(BlockType.DiamondOre),  I(ItemType.Diamond)));
        Recipes.Add(new SmeltRecipe(B(BlockType.Sand),        B(BlockType.Glass)));
        Recipes.Add(new SmeltRecipe(B(BlockType.CobbleStone), B(BlockType.Stone)));
        Recipes.Add(new SmeltRecipe(I(ItemType.RawPork),      I(ItemType.CookedPork)));
        Recipes.Add(new SmeltRecipe(I(ItemType.RawFish),      I(ItemType.CookedFish)));
        Recipes.Add(new SmeltRecipe(I(ItemType.ClayBall),      I(ItemType.Brick)));
        Recipes.Add(new SmeltRecipe(B(BlockType.Cactus),      I(ItemType.GreenDye)));

        // Logs keep their species in metadata and recipes match it exactly, so each species gets its own; charcoal is plain coal here
        foreach (var species in Enum.GetValues<TreeShape>())
        {
            Recipes.Add(new SmeltRecipe(ItemStack.FromBlock(BlockType.Wood, metadata: (byte)species), I(ItemType.Coal)));
        }
    }

    private static void RegisterFuels()
    {
        void Fuel(string key, int ticks) => FuelValues[key] = ticks;

        Fuel(ItemType.Coal.ToString(),         1600);
        Fuel(BlockType.Wood.ToString(),         300);
        Fuel(BlockType.Planks.ToString(),       150);
        Fuel(BlockType.WorkBench.ToString(),    300);
        Fuel(BlockType.WoodSlab.ToString(),      75);
        Fuel(BlockType.WoodenStair.ToString(),  300);
        Fuel(BlockType.Chest.ToString(),        300);
        Fuel(BlockType.Leaves.ToString(),        50);
        Fuel(ItemType.Stick.ToString(),          50);
    }
}
