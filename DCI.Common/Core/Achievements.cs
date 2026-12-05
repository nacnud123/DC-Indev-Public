using DCI.GameEntity;
using DCI.Items;
using DCI.Terrain;

namespace DCI.Core;

/// <summary>Saved by name, so only append and never rename</summary>
public enum AchievementId
{
    OpenInventory, MineWood, BuildWorkBench, BuildPickaxe, BuildFurnace, AcquireIron, BuildHoe, MakeBread,
    BakeCake, BuildBetterPickaxe, CookFish, OnARail, BuildSword, KillEnemy, KillCow, FlyPig,
}

public sealed record Achievement(AchievementId Id, string Name, AchievementId? Parent, string Description, ItemStack Icon);

/// <summary>Sixteen achievements in a tree; shared code reports what happened, the client decides what unlocks.</summary>
public static class Achievements
{
    public static readonly IReadOnlyList<Achievement> All =
    [
                new(AchievementId.OpenInventory, "Pack Check", null, "Open your inventory", ItemStack.FromBlock(BlockType.Chest)),
        new(AchievementId.MineWood, "Timber!", AchievementId.OpenInventory, "Chop down a log", ItemStack.FromBlock(BlockType.Wood)),
        new(AchievementId.BuildWorkBench, "Workshop", AchievementId.MineWood, "Make a crafting table", ItemStack.FromBlock(BlockType.WorkBench)),
        new(AchievementId.BuildPickaxe, "Breaking Ground", AchievementId.BuildWorkBench, "Make a wooden pickaxe", ItemStack.FromItem(ItemType.WoodPickaxe)),
        new(AchievementId.BuildFurnace, "Kindling", AchievementId.BuildPickaxe, "Make a furnace", ItemStack.FromBlock(BlockType.Furnace)),
        new(AchievementId.AcquireIron, "Metalworker", AchievementId.BuildFurnace, "Smelt some iron", ItemStack.FromItem(ItemType.IronBar)),
        new(AchievementId.BuildHoe, "Green Thumb", AchievementId.BuildWorkBench, "Make a hoe", ItemStack.FromItem(ItemType.WoodHoe)),
        new(AchievementId.MakeBread, "Fresh Loaf", AchievementId.BuildHoe, "Make some bread", ItemStack.FromItem(ItemType.Bread)),
        new(AchievementId.BakeCake, "Party Time", AchievementId.BuildHoe, "Make a cake", ItemStack.FromItem(ItemType.CakeItem)),
        new(AchievementId.BuildBetterPickaxe, "Sharper Edge", AchievementId.BuildPickaxe, "Make a stone pickaxe", ItemStack.FromItem(ItemType.StonePickaxe)),
        new(AchievementId.CookFish, "Catch of the Day", AchievementId.BuildFurnace, "Cook a fish", ItemStack.FromItem(ItemType.CookedFish)),
        new(AchievementId.OnARail, "Long Haul", AchievementId.AcquireIron, "Ride a minecart 1000 blocks", ItemStack.FromItem(ItemType.Minecart)),
        new(AchievementId.BuildSword, "Armed", AchievementId.BuildWorkBench, "Make a wooden sword", ItemStack.FromItem(ItemType.WoodSword)),
        new(AchievementId.KillEnemy, "Night Watch", AchievementId.BuildSword, "Kill a monster", ItemStack.FromItem(ItemType.Bone)),
        new(AchievementId.KillCow, "Tanner", AchievementId.BuildSword, "Get some leather", ItemStack.FromItem(ItemType.Leather)),
        new(AchievementId.FlyPig, "Hog Wild", AchievementId.KillCow, "Ride a pig off a cliff", ItemStack.FromItem(ItemType.Saddle)),
    ];

    public static Achievement Get(AchievementId id) => All[(int)id];

    public static event Action<Player, AchievementId>? Triggered;

    public static void Trigger(Player player, AchievementId id) => Triggered?.Invoke(player, id);
}

/// <summary>One player's unlocked achievements; each needs its parent first.</summary>
public sealed class AchievementTracker
{
    private readonly HashSet<AchievementId> mUnlocked = new();

    public bool Has(AchievementId id) => mUnlocked.Contains(id);

    public bool TryUnlock(AchievementId id)
    {
        if (mUnlocked.Contains(id))
            return false;

        if (Achievements.Get(id).Parent is { } parent && !mUnlocked.Contains(parent))
            return false;

        mUnlocked.Add(id);
        return true;
    }

    public List<string> Save() => mUnlocked.Select(id => id.ToString()).ToList();

    public void Load(IEnumerable<string>? names)
    {
        mUnlocked.Clear();
        foreach (var name in names ?? [])
        {
            if (Enum.TryParse(name, out AchievementId id))
            {
                mUnlocked.Add(id);
            }
        }
    }
}
