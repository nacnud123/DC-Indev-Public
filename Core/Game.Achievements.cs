using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Saving;
using DCI.Terrain;

namespace DCI.Core;

/// <summary>Achievements are client side: unlocked from what this player does, saved per world or per server.</summary>
public partial class Game
{
    private readonly AchievementTracker mAchievements = new();

    private const float ON_A_RAIL_DISTANCE = 1000f;
    private Vector3? mRideStart;

    /// <summary>Connected, a kill is the server's: the last mob we hit, and when, matched against its death animation</summary>
    private const long KILL_CREDIT_MS = 5000;
    private int mLastHitMobId = -1;
    private long mLastHitMs;

    private void InitAchievements()
    {
        Achievements.Triggered += (player, id) =>
        {
            if (player == mPlayer)
            {
                Unlock(id);
            }
        };
        PickupNotifier.ItemCollected += OnPickupForAchievements;
    }

    private void Unlock(AchievementId id)
    {
        if (mPlayer == null || !mAchievements.TryUnlock(id))
            return;
        
        mAchievementToast.ShowAchievement(Achievements.Get(id));
        ShowTransient($"Achievement get! {Achievements.Get(id).Name}", 3f);
        if (IsMultiplayer)
        {
            SaveMultiplayerAchievements();
        }
    }

    private void OnPickupForAchievements(ItemStack stack)
    {
        if (stack.IsBlock && stack.Block == BlockType.Wood)
        {
            Unlock(AchievementId.MineWood);
        }
        else if (!stack.IsBlock && stack.Item == ItemType.Leather)
        {
            Unlock(AchievementId.KillCow);
        }
    }

    internal void OnResultTaken(WindowKind kind, ItemStack taken)
    {
        if (kind == WindowKind.Furnace)
        {
            if (!taken.IsBlock && taken.Item == ItemType.IronBar)
            {
                Unlock(AchievementId.AcquireIron);
            }
            else if (!taken.IsBlock && taken.Item == ItemType.CookedFish)
            {
                Unlock(AchievementId.CookFish);
            }
            return;
        }

        AchievementId? id = taken.IsBlock
            ? taken.Block switch
            {
                BlockType.WorkBench => AchievementId.BuildWorkBench,
                BlockType.Furnace => AchievementId.BuildFurnace,
                _ => null,
            }
            : taken.Item switch
            {
                ItemType.WoodPickaxe => AchievementId.BuildPickaxe,
                ItemType.StonePickaxe => AchievementId.BuildBetterPickaxe,
                ItemType.WoodHoe => AchievementId.BuildHoe,
                ItemType.WoodSword => AchievementId.BuildSword,
                ItemType.Bread => AchievementId.MakeBread,
                ItemType.CakeItem => AchievementId.BakeCake,
                _ => null,
            };

        if (id is { } found)
        {
            Unlock(found);
        }
    }

    private void TickRideDistance()
    {
        if (mPlayer?.Vehicle is not MinecartEntity)
        {
            mRideStart = null;
            return;
        }

        var here = mPlayer.Position;
        mRideStart ??= here;

        float dx = here.X - mRideStart.Value.X, dz = here.Z - mRideStart.Value.Z;
        if (dx * dx + dz * dz >= ON_A_RAIL_DISTANCE * ON_A_RAIL_DISTANCE)
        {
            Unlock(AchievementId.OnARail);
        }
    }

    private void NoteAttackForAchievements(int mobId)
    {
        mLastHitMobId = mobId;
        mLastHitMs = Environment.TickCount64;
    }

    private void OnMobDeathForAchievements(int mobId, Entity mob)
    {
        if (mobId != mLastHitMobId || Environment.TickCount64 - mLastHitMs >= KILL_CREDIT_MS)
            return;

        mPlayer.Score++;
        if (mob.IsMonster)
        {
            Unlock(AchievementId.KillEnemy);
        }
    }

    private void LoadAchievements(IEnumerable<string>? names)
    {
        mAchievements.Load(names);
        mRideStart = null;
        mLastHitMobId = -1;
    }

    private string MultiplayerAchievementsPath()
    {
        string safe = string.Concat(mConnectingScreen.ServerAddress.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' ? c : '_'));
        string dir = Path.Combine(Serialization.SAVE_LOCATION, "Multiplayer");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, $"{safe}.achievements");
    }

    private void LoadMultiplayerAchievements()
    {
        string path = MultiplayerAchievementsPath();
        LoadAchievements(File.Exists(path) ? File.ReadAllLines(path) : null);
    }

    private void SaveMultiplayerAchievements()
    {
        try
        {
            File.WriteAllLines(MultiplayerAchievementsPath(), mAchievements.Save());
        }
        catch (IOException ex)
        {
            Console.WriteLine($"[Achievements] Could not save: {ex.Message}");
        }
    }
}
