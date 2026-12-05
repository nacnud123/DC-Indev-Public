namespace DCI.Items;

/// <summary>A crafting recipe: a shaped pattern (positions matter) or a shapeless list (only counts matter).</summary>
public class CraftingRecipe
{
    public readonly ItemStack?[] Ingredients;
    public readonly int Width;
    public readonly int Height;

    public readonly bool IsShaped;
    public readonly ItemStack Result;
    public const byte ANY_METADATA = 255;

    private CraftingRecipe(ItemStack result, int width, int height, bool shaped, ItemStack?[] ingredients)
    {
        Result = result;
        Width = width;
        Height = height;
        IsShaped = shaped;
        Ingredients = ingredients;
    }

    public static CraftingRecipe Shaped(ItemStack result, int width, int height, ItemStack?[] pattern)
    {
        if (pattern.Length != width * height)
            throw new ArgumentException($"Pattern length {pattern.Length} does not match {width}x{height}={width * height}");

        return new CraftingRecipe(result, width, height, true, pattern);
    }

    public static CraftingRecipe Shapeless(ItemStack result, ItemStack[] ingredients)
    {
        if (Array.Exists(ingredients, s => s.IsBlock && s.Metadata == ANY_METADATA))
            throw new ArgumentException("ANY_METADATA only works in shaped recipes");
        
        var nullable = new ItemStack?[ingredients.Length];
        for (int i = 0; i < ingredients.Length; i++)
        {
            nullable[i] = ingredients[i];
        }

        return new CraftingRecipe(result, ingredients.Length, 1, false, nullable);
    }

    public static bool Accepts(ItemStack recipeCell, ItemStack gridCell) =>
        recipeCell.IsBlock && recipeCell.Metadata == ANY_METADATA
            ? gridCell.IsBlock && gridCell.Block == recipeCell.Block
            : recipeCell == gridCell;
}
