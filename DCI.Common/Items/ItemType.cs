namespace DCI.Items;

/// <summary>Every non block item; each needs a matching Item subclass registered in ItemRegistry.</summary>
public enum ItemType : byte
{
    None = 0,

    WoodPickaxe,
    WoodSword,
    WoodAxe,
    WoodShovel,
    WoodHoe,

    StonePickaxe,
    StoneSword,
    StoneAxe,
    StoneShovel,
    StoneHoe,

    IronPickaxe,
    IronSword,
    IronAxe,
    IronShovel,
    IronHoe,

    GoldPickaxe,
    GoldSword,
    GoldAxe,
    GoldShovel,
    GoldHoe,

    DiamondPickaxe,
    DiamondSword,
    DiamondAxe,
    DiamondShovel,
    DiamondHoe,

    FlintSteel,

    Stick,

    Diamond,
    Coal,
    IronBar,
    GoldBar,
    Sulfur,
    Flint,
    Bone,
    Feather,
    String,
    VoltiteDust,
    Brick,

    Bucket,
    WaterBucket,
    LavaBucket,

    Painting,
    Lever,
    Door,
    Trapdoor,
    Ladder,
    Sign,
    Bed,

    Boat,
    Minecart,

    Bread,
    Wheat,
    EmptyBowl,
    Stew,
    Seeds,
    RawPork,
    CookedPork,
    Apple,
    GoldenApple,
    SugarCaneItem,

    Bow,
    Arrow,

    LeatherHelmet,
    LeatherChest,
    LeatherLegs,
    LeatherBoots,

    IronHelmet,
    IronChest,
    IronLegs,
    IronBoots,

    GoldHelmet,
    GoldChest,
    GoldLegs,
    GoldBoots,

    DiamondHelmet,
    DiamondChest,
    DiamondLegs,
    DiamondBoots,

    OrangeDye,
    MagentaDye,
    LightBlueDye,
    YellowDye,
    LimeDye,
    PinkDye,
    GrayDye,
    LightGrayDye,
    CyanDye,
    PurpleDye,
    Mithril,
    BrownDye,
    GreenDye,
    RedDye,
    BlackDye,
    Shears,
    BoneMeal,
    Leather,
    MilkBucket,
    Egg,
    InkSac,
    Slimeball,

    Clock,
    Compass,
    Map,

    Snowball,

    FishingRod,
    RawFish,
    CookedFish,
    
    ClayBall,
    
    Suguar, Paper, Book, GlowstoneDust,
    Cookie, CakeItem, Saddle,
    RecordCruise, RecordRain,
    StorageMinecart, PoweredMinecart,
    SpawnEggZombie, SpawnEggSkeleton, SpawnEggSpider, SpawnEggCreeper, SpawnEggSlime, SpawnEggZombiePigman, SpawnEggWolf,
    SpawnEggSquid, SpawnEggGhast, SpawnEggPig, SpawnEggSheep, SpawnEggCow, SpawnEggChicken,

    ChainHelmet, ChainChest, ChainLegs, ChainBoots,
}

/// <summary>What kind of tool an item is, for mining speed rules and animations.</summary>
public enum ToolType : byte
{
    None,
    Pickaxe,
    Sword,
    Axe,
    Shovel,
    Hoe,
    Bow,
    Misc
}

/// <summary>Material tier for tools; drives mining speed, durability, and attack damage scaling.</summary>
public enum ToolTier : byte
{
    None,
    Wood,
    Stone,
    Iron,
    Gold,
    Diamond
}

/// <summary>Equipment slot an armor piece occupies (helmet/chestplate/leggings/boots).</summary>
public enum ArmorSlot : byte
{
    Head,
    Chest,
    Legs,
    Feet
}

/// <summary>Material tier for armor; drives armor points per piece.</summary>
public enum ArmorTier : byte
{
    Leather,
    Iron,
    Gold,
    Diamond,
    Chain
}