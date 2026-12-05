using DCI.Terrain;

namespace DCI.Items;

/// <summary>Static registry of every crafting recipe; matched linearly (first match wins) against a live crafting grid.</summary>
public static class CraftingRegistry
{
    private static readonly List<CraftingRecipe> Recipes = new();

    static CraftingRegistry() => RegisterAll();

    public static void Register(CraftingRecipe recipe) => Recipes.Add(recipe);

    public static CraftingRecipe? FindMatch(ItemStack?[] grid, int gridWidth, int gridHeight)
    {
        foreach (var recipe in Recipes)
        {
            bool matched = recipe.IsShaped
                ? MatchShaped(recipe, grid, gridWidth, gridHeight)
                : MatchShapeless(recipe, grid);

            if (matched) return recipe;
        }

        return null;
    }

    private static bool MatchShaped(CraftingRecipe recipe, ItemStack?[] grid, int gridWidth, int gridHeight)
    {
        int minRow = gridHeight, maxRow = -1;
        int minCol = gridWidth, maxCol = -1;

        for (int r = 0; r < gridHeight; r++)
        {
            for (int c = 0; c < gridWidth; c++)
            {
                if (grid[r * gridWidth + c] == null)
                    continue;

                if (r < minRow)
                    minRow = r;

                if (r > maxRow)
                    maxRow = r;

                if (c < minCol)
                    minCol = c;

                if (c > maxCol)
                    maxCol = c;
            }
        }

        if (maxRow == -1)
            return false;

        int contentWidth = maxCol - minCol + 1;
        int contentHeight = maxRow - minRow + 1;

        if (contentWidth != recipe.Width || contentHeight != recipe.Height)
            return false;

        return ComparePattern(recipe, grid, gridWidth, minRow, minCol, false)
               || (recipe.Width > 1 && ComparePattern(recipe, grid, gridWidth, minRow, minCol, true));
    }

    private static bool ComparePattern(CraftingRecipe recipe, ItemStack?[] grid, int gridWidth, int minRow, int minCol,
        bool mirrorH)
    {
        for (int r = 0; r < recipe.Height; r++)
        {
            for (int c = 0; c < recipe.Width; c++)
            {
                int recipeCol = mirrorH ? (recipe.Width - 1 - c) : c;
                var gridCell = grid[(minRow + r) * gridWidth + (minCol + c)];
                var recipeCell = recipe.Ingredients[r * recipe.Width + recipeCol];

                if (recipeCell == null && gridCell != null)
                    return false;

                if (recipeCell != null && gridCell == null)
                    return false;

                if (recipeCell != null && !CraftingRecipe.Accepts(recipeCell.Value, gridCell!.Value))
                    return false;
            }
        }

        return true;
    }

    private static bool MatchShapeless(CraftingRecipe recipe, ItemStack?[] grid)
    {
        var gridCounts = CountItems(grid);
        var recipeCounts = CountItems(recipe.Ingredients);

        if (gridCounts.Count != recipeCounts.Count)
            return false;

        foreach (var (item, count) in recipeCounts)
        {
            if (!gridCounts.TryGetValue(item, out int gridCount) || gridCount != count)
                return false;
        }

        return true;
    }

    private static Dictionary<ItemStack, int> CountItems(ItemStack?[] slots)
    {
        var counts = new Dictionary<ItemStack, int>();
        foreach (var slot in slots)
        {
            if (slot == null)
                continue;

            counts.TryGetValue(slot.Value, out int n);
            counts[slot.Value] = n + 1;
        }

        return counts;
    }

    private static void RegisterAll()
    {
        // Short aliases so pattern arrays read as visual grids below
        ItemStack B(BlockType b, int n = 1) => ItemStack.FromBlock(b, n);
        ItemStack I(ItemType t, int n = 1) => ItemStack.FromItem(t, n);

        var w = B(BlockType.Wood).WithMetadata(CraftingRecipe.ANY_METADATA);
        var p = B(BlockType.Planks);
        var c = B(BlockType.CobbleStone);
        var s = I(ItemType.Stick);
        var di = I(ItemType.Diamond);
        var fe = I(ItemType.IronBar);
        var au = I(ItemType.GoldBar);
        var st = I(ItemType.String);
        var wo = B(BlockType.Wool); // metadata 0 = white

        Register(CraftingRecipe.Shaped(B(BlockType.Planks, 4), 1, 1, [w]));

        Register(CraftingRecipe.Shaped(I(ItemType.Stick, 4), 1, 2, [
            p,
            p
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.WorkBench), 2, 2, [
            p, p,
            p, p
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.Bricks), 2, 2, [
            I(ItemType.Brick), I(ItemType.Brick),
            I(ItemType.Brick), I(ItemType.Brick)
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.Chest), 3, 3, [
            p, p, p,
            p, null, p,
            p, p, p
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.Furnace), 3, 3, [
            c, c, c,
            c, null, c,
            c, c, c
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.Stoneslab, 6), 3, 1, [c, c, c]));
        Register(CraftingRecipe.Shaped(B(BlockType.WoodSlab, 6), 3, 1, [p, p, p]));

        Register(CraftingRecipe.Shaped(B(BlockType.WoodenStair, 4), 3, 3, [
            p, null, null,
            p, p, null,
            p, p, p
        ]));
        var sm = B(BlockType.Stone);
        Register(CraftingRecipe.Shaped(B(BlockType.StoneStair, 4), 3, 3, [
            sm, null, null,
            sm, sm, null,
            sm, sm, sm
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.WoodPickaxe), 3, 3, [
            p, p, p,
            null, s, null,
            null, s, null
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.WoodSword), 1, 3, [
            p,
            p,
            s
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.WoodAxe), 2, 3, [
            p, p,
            p, s,
            null, s
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.WoodShovel), 1, 3, [
            p,
            s,
            s
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.WoodHoe), 2, 3, [
            p, p,
            null, s,
            null, s
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.StonePickaxe), 3, 3, [
            c, c, c,
            null, s, null,
            null, s, null
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.StoneSword), 1, 3, [
            c,
            c,
            s
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.StoneAxe), 2, 3, [
            c, c,
            c, s,
            null, s
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.StoneShovel), 1, 3, [
            c,
            s,
            s
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.StoneHoe), 2, 3, [
            c, c,
            null, s,
            null, s
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.IronPickaxe), 3, 3, [
            fe, fe, fe,
            null, s, null,
            null, s, null
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.IronSword), 1, 3, [
            fe,
            fe,
            s
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.IronAxe), 2, 3, [
            fe, fe,
            fe, s,
            null, s
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.IronShovel), 1, 3, [
            fe,
            s,
            s
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.IronHoe), 2, 3, [
            fe, fe,
            null, s,
            null, s
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.GoldPickaxe), 3, 3, [
            au, au, au,
            null, s, null,
            null, s, null
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.GoldSword), 1, 3, [
            au,
            au,
            s
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.GoldAxe), 2, 3, [
            au, au,
            au, s,
            null, s
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.GoldShovel), 1, 3, [
            au,
            s,
            s
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.GoldHoe), 2, 3, [
            au, au,
            null, s,
            null, s
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.DiamondPickaxe), 3, 3, [
            di, di, di,
            null, s, null,
            null, s, null
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.DiamondSword), 1, 3, [
            di,
            di,
            s
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.DiamondAxe), 2, 3, [
            di, di,
            di, s,
            null, s
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.DiamondShovel), 1, 3, [
            di,
            s,
            s
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.DiamondHoe), 2, 3, [
            di, di,
            null, s,
            null, s
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.IronHelmet), 3, 2, [
            fe, fe, fe,
            fe, null, fe
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.IronChest), 3, 3, [
            fe, null, fe,
            fe, fe, fe,
            fe, fe, fe
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.IronLegs), 3, 3, [
            fe, fe, fe,
            fe, null, fe,
            fe, null, fe
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.IronBoots), 3, 2, [
            fe, null, fe,
            fe, null, fe
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.GoldHelmet), 3, 2, [
            au, au, au,
            au, null, au
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.GoldChest), 3, 3, [
            au, null, au,
            au, au, au,
            au, au, au
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.GoldLegs), 3, 3, [
            au, au, au,
            au, null, au,
            au, null, au
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.GoldBoots), 3, 2, [
            au, null, au,
            au, null, au
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.DiamondHelmet), 3, 2, [
            di, di, di,
            di, null, di
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.DiamondChest), 3, 3, [
            di, null, di,
            di, di, di,
            di, di, di
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.DiamondLegs), 3, 3, [
            di, di, di,
            di, null, di,
            di, null, di
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.DiamondBoots), 3, 2, [
            di, null, di,
            di, null, di
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.Torch, 4), 1, 2, [
            I(ItemType.Coal),
            s
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.VoltiteTorchLit), 1, 2, [
            I(ItemType.VoltiteDust),
            B(BlockType.Torch)
        ]));
        Register(CraftingRecipe.Shaped(B(BlockType.Lever), 1, 2, [
            s,
            c
        ]));
        Register(CraftingRecipe.Shaped(B(BlockType.StoneButton), 1, 1, [B(BlockType.Stone)]));
        Register(CraftingRecipe.Shaped(B(BlockType.StonePlate), 2, 1, [B(BlockType.Stone), B(BlockType.Stone)]));
        Register(CraftingRecipe.Shaped(B(BlockType.WoodPlate), 2, 1, [p, p]));
        Register(CraftingRecipe.Shaped(B(BlockType.VoltiteRepeaterOff), 3, 2, [
            B(BlockType.VoltiteTorchLit), I(ItemType.VoltiteDust), B(BlockType.VoltiteTorchLit),
            B(BlockType.Stone), B(BlockType.Stone), B(BlockType.Stone)
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.WoodDoor), 2, 3, [
            p, p,
            p, p,
            p, p
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.EmptyBowl), 3, 2, [
            p, null, p,
            null, p, null
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.Bread), 3, 1,
            [I(ItemType.Wheat), I(ItemType.Wheat), I(ItemType.Wheat)]));
        Register(CraftingRecipe.Shapeless(I(ItemType.Stew), [
            B(BlockType.BrownMushroom), B(BlockType.RedMushroom), I(ItemType.EmptyBowl)
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.Bow), 3, 3, [
            st, s, null,
            st, null, s,
            st, s, null
        ]));
        Register(CraftingRecipe.Shaped(I(ItemType.Arrow, 4), 1, 3, [
            I(ItemType.Flint),
            s,
            I(ItemType.Feather)
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.FishingRod), 3, 3, [
            null, null, s,
            null, s, st,
            s, null, st
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.Painting), 3, 3, [
            s, s, s,
            s, wo, s,
            s, s, s
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.Bucket), 3, 2, [
            fe, null, fe,
            null, fe, null
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.Shears), 2, 2, [
            null, fe,
            fe, null
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.Ladder, 3), 3, 3, [
            s, null, s,
            s, s, s,
            s, null, s
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.Trapdoor, 2), 3, 2, [
            p, p, p,
            p, p, p
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.Fence, 2), 3, 2, [
            s, p, s,
            s, p, s
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.Sign), 3, 3, [
            p, p, p,
            p, p, p,
            null, s, null
        ]));

        var anyWool = wo.WithMetadata(CraftingRecipe.ANY_METADATA);

        Register(CraftingRecipe.Shaped(B(BlockType.Bed), 3, 2, [
            anyWool, anyWool, anyWool,
            p, p, p
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.Boat), 3, 2, [
            p, null, p,
            p, p, p
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.Rail, 16), 3, 3, [
            fe, null, fe,
            fe, s, fe,
            fe, null, fe
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.PoweredRail, 6), 3, 3, [
            au, null, au,
            au, s, au,
            au, I(ItemType.VoltiteDust), au
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.Minecart), 3, 2, [
            fe, null, fe,
            fe, fe, fe
        ]));

        (ItemType Dye, byte Metadata)[] dyeColors =
        [
            (ItemType.OrangeDye, 1), (ItemType.MagentaDye, 2), (ItemType.LightBlueDye, 3),
            (ItemType.YellowDye, 4), (ItemType.LimeDye, 5), (ItemType.PinkDye, 6), (ItemType.GrayDye, 7),
            (ItemType.LightGrayDye, 8), (ItemType.CyanDye, 9), (ItemType.PurpleDye, 10), (ItemType.Mithril, 11),
            (ItemType.BrownDye, 12), (ItemType.GreenDye, 13), (ItemType.RedDye, 14), (ItemType.InkSac, 15),
        ];
        foreach (var (dye, metadata) in dyeColors)
        {
            Register(CraftingRecipe.Shapeless(ItemStack.FromBlock(BlockType.Wool, 1, metadata),
                [B(BlockType.Wool), I(dye)]));
        }

        // Bleaching: coloured wool plus bone meal gives white wool, one recipe per colour since shapeless recipes need exact stacks
        for (byte metadata = 1; metadata <= 15; metadata++)
        {
            Register(CraftingRecipe.Shapeless(ItemStack.FromBlock(BlockType.Wool, 1, 0),
                [ItemStack.FromBlock(BlockType.Wool, 1, metadata), I(ItemType.BoneMeal)]));
        }

        foreach (var (item, block) in new[]
                 {
                     (ItemType.IronBar, BlockType.IronBlock), (ItemType.GoldBar, BlockType.GoldBlock),
                     (ItemType.Diamond, BlockType.DiamondBlock), (ItemType.Mithril, BlockType.MithrilBlock),
                 })
        {
            var one = I(item);
            Register(CraftingRecipe.Shaped(B(block), 3, 3, [
                one, one, one,
                one, one, one,
                one, one, one
            ]));

            Register(CraftingRecipe.Shapeless(I(item, 9), [B(block)]));
        }

        Register(CraftingRecipe.Shaped(B(BlockType.SnowBlock), 2, 2, [
            I(ItemType.Snowball), I(ItemType.Snowball),
            I(ItemType.Snowball), I(ItemType.Snowball)
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.JackOLantern), 1, 2, [
            B(BlockType.Pumpkin),
            B(BlockType.Torch)
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.CobbleStair, 4), 3, 3, [
            c, null, null,
            c, c, null,
            c, c, c
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.SandstoneSlab, 6), 3, 1,
        [
            B(BlockType.Sandstone), B(BlockType.Sandstone), B(BlockType.Sandstone)
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.CobbleSlab, 6), 3, 1,
        [
            c, c, c
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.Clay), 2, 2, [
            I(ItemType.ClayBall), I(ItemType.ClayBall),
            I(ItemType.ClayBall), I(ItemType.ClayBall)
        ]));

        var sug = I(ItemType.Suguar);
        var pap = I(ItemType.Paper);
        var rs = I(ItemType.VoltiteDust);
        var gl = I(ItemType.GlowstoneDust);

        Register(CraftingRecipe.Shapeless(I(ItemType.Suguar), [I(ItemType.SugarCaneItem)]));
        Register(CraftingRecipe.Shaped(I(ItemType.Paper, 3), 3, 1,
            [I(ItemType.SugarCaneItem), I(ItemType.SugarCaneItem), I(ItemType.SugarCaneItem)]));
        Register(CraftingRecipe.Shaped(I(ItemType.Book), 1, 3, [pap, pap, pap]));
        Register(CraftingRecipe.Shaped(B(BlockType.Glowstone), 2, 2, [gl, gl, gl, gl]));


        Register(CraftingRecipe.Shaped(I(ItemType.Cookie, 8), 3, 1,
            [I(ItemType.Wheat), I(ItemType.BrownDye), I(ItemType.Wheat)]));

        var milk = I(ItemType.MilkBucket);
        var wh = I(ItemType.Wheat);
        Register(CraftingRecipe.Shaped(I(ItemType.CakeItem), 3, 3, [
            milk, milk, milk,
            sug, I(ItemType.Egg), sug,
            wh, wh, wh
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.Bookcase), 3, 3, [
            p, p, p,
            I(ItemType.Book), I(ItemType.Book), I(ItemType.Book),
            p, p, p
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.NoteBlock), 3, 3, [
            p, p, p,
            p, rs, p,
            p, p, p
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.Jukebox), 3, 3, [
            p, p, p,
            p, I(ItemType.Diamond), p,
            p, p, p
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.Dispenser), 3, 3, [
            c, c, c,
            c, I(ItemType.Bow), c,
            c, rs, c
        ]));

        Register(CraftingRecipe.Shaped(B(BlockType.Piston), 3, 3, [
            p, p, p,
            c, fe, c,
            c, rs, c
        ]));
        Register(CraftingRecipe.Shapeless(B(BlockType.StickyPiston),
            [B(BlockType.Piston), I(ItemType.Slimeball)]));

        Register(CraftingRecipe.Shaped(B(BlockType.DetectorRail, 6), 3, 3, [
            fe, null, fe,
            fe, B(BlockType.StonePlate), fe,
            fe, rs, fe
        ]));

        Register(CraftingRecipe.Shapeless(I(ItemType.StorageMinecart), [I(ItemType.Minecart), B(BlockType.Chest)]));
        Register(CraftingRecipe.Shapeless(I(ItemType.PoweredMinecart), [I(ItemType.Minecart), B(BlockType.Furnace)]));

        Register(CraftingRecipe.Shaped(B(BlockType.IronDoor), 2, 3, [
            fe, fe,
            fe, fe,
            fe, fe
        ]));

        var gb = B(BlockType.GoldBlock);
        Register(CraftingRecipe.Shaped(I(ItemType.GoldenApple), 3, 3, [
            gb, gb, gb,
            gb, I(ItemType.Apple), gb,
            gb, gb, gb
        ]));

        Register(CraftingRecipe.Shaped(I(ItemType.Saddle), 3, 2, [
            null, I(ItemType.Leather), null,
            I(ItemType.Leather), fe, I(ItemType.Leather)
        ]));
    }
}