using System.Linq;
using DCI.GameEntity;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Items;

public static class ItemRegistry
{
    private static readonly Dictionary<ItemType, Item> Items = new();

    static ItemRegistry()
    {
        Register(
            new ToolItem(ItemType.WoodPickaxe, "Wooden Pickaxe", Uv(0, 0), ToolType.Pickaxe, ToolTier.Wood),
            new ToolItem(ItemType.WoodSword, "Wooden Sword", Uv(1, 0), ToolType.Sword, ToolTier.Wood),
            new ToolItem(ItemType.WoodAxe, "Wooden Axe", Uv(2, 0), ToolType.Axe, ToolTier.Wood),
            new ToolItem(ItemType.WoodShovel, "Wooden Shovel", Uv(3, 0), ToolType.Shovel, ToolTier.Wood),
            new ToolItem(ItemType.WoodHoe, "Wooden Hoe", Uv(4, 0), ToolType.Hoe, ToolTier.Wood));

        Register(
            new ToolItem(ItemType.StonePickaxe, "Stone Pickaxe", Uv(0, 1), ToolType.Pickaxe, ToolTier.Stone),
            new ToolItem(ItemType.StoneSword, "Stone Sword", Uv(1, 1), ToolType.Sword, ToolTier.Stone),
            new ToolItem(ItemType.StoneAxe, "Stone Axe", Uv(2, 1), ToolType.Axe, ToolTier.Stone),
            new ToolItem(ItemType.StoneShovel, "Stone Shovel", Uv(3, 1), ToolType.Shovel, ToolTier.Stone),
            new ToolItem(ItemType.StoneHoe, "Stone Hoe", Uv(4, 1), ToolType.Hoe, ToolTier.Stone));

        Register(
            new ToolItem(ItemType.IronPickaxe, "Iron Pickaxe", Uv(0, 2), ToolType.Pickaxe, ToolTier.Iron),
            new ToolItem(ItemType.IronSword, "Iron Sword", Uv(1, 2), ToolType.Sword, ToolTier.Iron),
            new ToolItem(ItemType.IronAxe, "Iron Axe", Uv(2, 2), ToolType.Axe, ToolTier.Iron),
            new ToolItem(ItemType.IronShovel, "Iron Shovel", Uv(3, 2), ToolType.Shovel, ToolTier.Iron),
            new ToolItem(ItemType.IronHoe, "Iron Hoe", Uv(4, 2), ToolType.Hoe, ToolTier.Iron));

        Register(
            new ToolItem(ItemType.GoldPickaxe, "Gold Pickaxe", Uv(0, 3), ToolType.Pickaxe, ToolTier.Gold),
            new ToolItem(ItemType.GoldSword, "Gold Sword", Uv(1, 3), ToolType.Sword, ToolTier.Gold),
            new ToolItem(ItemType.GoldAxe, "Gold Axe", Uv(2, 3), ToolType.Axe, ToolTier.Gold),
            new ToolItem(ItemType.GoldShovel, "Gold Shovel", Uv(3, 3), ToolType.Shovel, ToolTier.Gold),
            new ToolItem(ItemType.GoldHoe, "Gold Hoe", Uv(4, 3), ToolType.Hoe, ToolTier.Gold));

        Register(
            new ToolItem(ItemType.DiamondPickaxe, "Diamond Pickaxe", Uv(0, 4), ToolType.Pickaxe, ToolTier.Diamond),
            new ToolItem(ItemType.DiamondSword, "Diamond Sword", Uv(1, 4), ToolType.Sword, ToolTier.Diamond),
            new ToolItem(ItemType.DiamondAxe, "Diamond Axe", Uv(2, 4), ToolType.Axe, ToolTier.Diamond),
            new ToolItem(ItemType.DiamondShovel, "Diamond Shovel", Uv(3, 4), ToolType.Shovel, ToolTier.Diamond),
            new ToolItem(ItemType.DiamondHoe, "Diamond Hoe", Uv(4, 4), ToolType.Hoe, ToolTier.Diamond));

        Register(new ItemFlintSteel(), new ItemBow());

        Register(new ItemBucketEmpty(), new ItemBucketWater(), new ItemBucketLava());

        Register(
            new BasicItem(ItemType.Stick, "Stick", Uv(0, 5)),
            new BasicItem(ItemType.Diamond, "Diamond", Uv(2, 5)),
            new BasicItem(ItemType.Coal, "Coal", Uv(1, 5)),
            new BasicItem(ItemType.IronBar, "Iron Bar", Uv(3, 5)),
            new BasicItem(ItemType.GoldBar, "Gold Bar", Uv(4, 5)),
            new BasicItem(ItemType.Sulfur, "Sulfur", Uv(6, 5)),
            new BasicItem(ItemType.Flint, "Flint", Uv(5, 5)),
            new ItemBone(),
            new BasicItem(ItemType.Feather, "Feather", Uv(14, 5)),
            new BasicItem(ItemType.String, "String", Uv(13, 5)),
            new BasicItem(ItemType.Wheat, "Wheat", Uv(1, 6)),
            new BasicItem(ItemType.EmptyBowl, "Empty Bowl", Uv(13, 6)),
            new BasicItem(ItemType.Arrow, "Arrow", Uv(12, 0)),
            new BasicItem(ItemType.Leather, "Leather", Uv(12, 5)),
            new BasicItem(ItemType.InkSac, "Ink Sac", Uv(15, 8)),
            new BasicItem(ItemType.Slimeball, "Gloop Ball", Uv(11, 5)),
            new BasicItem(ItemType.ClayBall, "Clay Ball", Uv(9, 5)),
            new BasicItem(ItemType.Brick, "Brick", Uv(10, 5))
        );

        Register(new ItemVoltiteDust());

        Register(
            new FoodItem(ItemType.Apple, "Apple", Uv(5, 6), 4),
            new FoodItem(ItemType.GoldenApple, "Golden Apple", Uv(6, 6), 20),
            new FoodItem(ItemType.RawPork, "Raw Pork", Uv(8, 6), 3),
            new FoodItem(ItemType.CookedPork, "Cooked Pork", Uv(9, 6), 8),
            new FoodItem(ItemType.Bread, "Bread", Uv(7, 6), 5),
            new FoodItem(ItemType.Stew, "Mushroom Stew", Uv(14, 6), 6, maxStack: 1),
            new FoodItem(ItemType.RawFish, "Raw Fish", Uv(10, 6), 2),
            new FoodItem(ItemType.CookedFish, "Cooked Fish", Uv(11, 6), 5));

        Register(new ItemPainting());

        Register(new ItemBoat(), new ItemMinecart());
        Register(
            new ItemMinecart(ItemType.StorageMinecart, "Minecart with Chest", MinecartEntity.CartKind.Storage,
                UvHelper.FromTileCoords(12, 3)),
            new ItemMinecart(ItemType.PoweredMinecart, "Minecart with Furnace", MinecartEntity.CartKind.Powered,
                UvHelper.FromTileCoords(13, 3)));

        Register(
            new ArmorItem(ItemType.LeatherHelmet, "Leather Helmet", Uv(5, 0), ArmorSlot.Head, ArmorTier.Leather, 56,
                1),
            new ArmorItem(ItemType.LeatherChest, "Leather Chestplate", Uv(5, 1), ArmorSlot.Chest, ArmorTier.Leather,
                81, 3),
            new ArmorItem(ItemType.LeatherLegs, "Leather Leggings", Uv(5, 2), ArmorSlot.Legs, ArmorTier.Leather, 76, 2),
            new ArmorItem(ItemType.LeatherBoots, "Leather Boots", Uv(5, 3), ArmorSlot.Feet, ArmorTier.Leather, 66, 1),
            new ArmorItem(ItemType.IronHelmet, "Iron Helmet", Uv(7, 0), ArmorSlot.Head, ArmorTier.Iron, 166, 2),
            new ArmorItem(ItemType.IronChest, "Iron Chestplate", Uv(7, 1), ArmorSlot.Chest, ArmorTier.Iron, 241, 6),
            new ArmorItem(ItemType.IronLegs, "Iron Leggings", Uv(7, 2), ArmorSlot.Legs, ArmorTier.Iron, 226, 5),
            new ArmorItem(ItemType.IronBoots, "Iron Boots", Uv(7, 3), ArmorSlot.Feet, ArmorTier.Iron, 196, 2),
            new ArmorItem(ItemType.GoldHelmet, "Gold Helmet", Uv(8, 0), ArmorSlot.Head, ArmorTier.Gold, 78, 2),
            new ArmorItem(ItemType.GoldChest, "Gold Chestplate", Uv(8, 1), ArmorSlot.Chest, ArmorTier.Gold, 113, 5),
            new ArmorItem(ItemType.GoldLegs, "Gold Leggings", Uv(8, 2), ArmorSlot.Legs, ArmorTier.Gold, 106, 3),
            new ArmorItem(ItemType.GoldBoots, "Gold Boots", Uv(8, 3), ArmorSlot.Feet, ArmorTier.Gold, 92, 1),
            new ArmorItem(ItemType.ChainHelmet, "Chain Helmet", Uv(6, 0), ArmorSlot.Head, ArmorTier.Chain, 166, 2),
            new ArmorItem(ItemType.ChainChest, "Chain Chestplate", Uv(6, 1), ArmorSlot.Chest, ArmorTier.Chain, 241, 5),
            new ArmorItem(ItemType.ChainLegs, "Chain Leggings", Uv(6, 2), ArmorSlot.Legs, ArmorTier.Chain, 226, 4),
            new ArmorItem(ItemType.ChainBoots, "Chain Boots", Uv(6, 3), ArmorSlot.Feet, ArmorTier.Chain, 196, 1),
            new ArmorItem(ItemType.DiamondHelmet, "Diamond Helmet", Uv(9, 0), ArmorSlot.Head, ArmorTier.Diamond, 364,
                3),
            new ArmorItem(ItemType.DiamondChest, "Diamond Chestplate", Uv(9, 1), ArmorSlot.Chest, ArmorTier.Diamond,
                529, 8),
            new ArmorItem(ItemType.DiamondLegs, "Diamond Leggings", Uv(9, 2), ArmorSlot.Legs, ArmorTier.Diamond, 496,
                6),
            new ArmorItem(ItemType.DiamondBoots, "Diamond Boots", Uv(9, 3), ArmorSlot.Feet, ArmorTier.Diamond, 430, 3));

        Register(new ItemShears(), new ItemBoneMeal(), new ItemBucketMilk(), new ItemSugarCaneItem(), new ItemSeeds());

        Register(
            new ItemDye(ItemType.OrangeDye, 1, 1, 8),
            new ItemDye(ItemType.MagentaDye, 2, 2, 8),
            new ItemDye(ItemType.LightBlueDye, 3, 3, 8),
            new ItemDye(ItemType.YellowDye, 4, 4, 8),
            new ItemDye(ItemType.LimeDye, 5, 5, 8),
            new ItemDye(ItemType.PinkDye, 6, 6, 8),
            new ItemDye(ItemType.GrayDye, 7, 7, 8),
            new ItemDye(ItemType.LightGrayDye, 8, 8, 8),
            new ItemDye(ItemType.CyanDye, 9, 9, 8),
            new ItemDye(ItemType.PurpleDye, 10, 10, 8),
            new ItemDye(ItemType.Mithril, 11, 11, 8),
            new ItemDye(ItemType.BrownDye, 12, 12, 8),
            new ItemDye(ItemType.GreenDye, 13, 13, 8),
            new ItemDye(ItemType.RedDye, 14, 14, 8),
            new ItemDye(ItemType.BlackDye, 15, 15, 8));

        Register(new ItemClock(), new ItemCompass(), new ItemMap());

        Register(new ItemSnowball(), new ItemEgg());

        Register(new ItemFishingRod());

        Register(new ItemCake());

        Register(
            new BasicItem(ItemType.GlowstoneDust, "Lumen Dust", Uv(7, 5)),
            new ItemSaddle(),
            new BasicItem(ItemType.Suguar, "Sugar", Uv(3, 6)),
            new BasicItem(ItemType.Paper, "Paper", Uv(0, 7)),
            new BasicItem(ItemType.Book, "Book", Uv(1, 7)),
            new ItemRecord(ItemType.RecordCruise, "Music Disc - cruise", Uv(9, 7), trackId: 1),
            new ItemRecord(ItemType.RecordRain, "Music Disc - rain", Uv(10, 7), trackId: 2));

        Register(new FoodItem(ItemType.Cookie, "Cookie", Uv(12, 6), 1, maxStack: 8));

        Register(
            new ItemSpawnEgg(ItemType.SpawnEggZombie, "Shambler", 0x00AFAF),
            new ItemSpawnEgg(ItemType.SpawnEggSkeleton, "Bonewalker", 0xC1C1C1),
            new ItemSpawnEgg(ItemType.SpawnEggSpider, "Skitterer", 0x342D27),
            new ItemSpawnEgg(ItemType.SpawnEggCreeper, "Stalker", 0x0DA70B),
            new ItemSpawnEgg(ItemType.SpawnEggSlime, "Gloop", 0x51A03E),
            new ItemSpawnEgg(ItemType.SpawnEggZombiePigman, "Ashwalker", 0xEA9393),
            new ItemSpawnEgg(ItemType.SpawnEggWolf, "Wolf", 0xD7D3D3),
            new ItemSpawnEgg(ItemType.SpawnEggSquid, "Squid", 0x223B4D),
            new ItemSpawnEgg(ItemType.SpawnEggGhast, "Wailer", 0xF9F9F9),
            new ItemSpawnEgg(ItemType.SpawnEggPig, "Pig", 0xF0A5A2),
            new ItemSpawnEgg(ItemType.SpawnEggSheep, "Sheep", 0xE7E7E7),
            new ItemSpawnEgg(ItemType.SpawnEggCow, "Cow", 0x443626),
            new ItemSpawnEgg(ItemType.SpawnEggChicken, "Chicken", 0xA1A1A1));
    }

    private static TextureCoords Uv(int col, int row) => UvHelper.FromTileCoords(col, row);

    private static void Register(params Item[] items)
    {
        foreach (var item in items)
        {
            Items[item.Type] = item;
        }
    }

    public static Item Get(ItemType type)
    {
        if (Items.TryGetValue(type, out var item))
            return item;

        throw new ArgumentException($"Unknown item type: {type}");
    }

    public static IEnumerable<(ItemType, Item)> GetAll() => Items.Select(kv => (kv.Key, kv.Value));

    public static string GetName(ItemType type) => Get(type).Name;
    public static TextureCoords GetItemCoords(ItemType type) => Get(type).ItemCoords;
}