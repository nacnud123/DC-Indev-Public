using DCI.Core;
using DCI.GameEntity;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Utils;

namespace DCI.Items;

/// <summary>Right click casts when no bobber is out, and reels in when one is.</summary>
public class ItemFishingRod : Item
{
    public override ItemType Type => ItemType.FishingRod;
    public override string Name => "Fishing Rod";
    public override int MaxDurability => 64;
    public override int MaxStackSize => 1;
    public override bool SkipBlockRaycast => true;

    public override TextureCoords ItemCoords =>
        GameContext.Current.GetPlayer?.ActiveBobber is { IsAlive: true }
            ? UvHelper.FromTileCoords(14, 0)
            : UvHelper.FromTileCoords(13, 0);

    public override bool OnUse(World world, Vector3i blockPos, Vector3i? placePos)
    {
        var player = GameContext.Current.GetPlayer;
        if (player == null)
            return false;

        if (player.ActiveBobber is not { IsAlive: true })
        {
            player.ActiveBobber = new BobberEntity(player);
            world.AddEntity(player.ActiveBobber);
            return false;
        }

        // Reeling in wears the rod by 0 to 3 depending on the catch, so it reports nothing used to avoid 1 more
        int damage = player.ActiveBobber.CatchFish();
        player.ActiveBobber = null;

        var inv = GameContext.Current.PlayerInventory;
        if (damage > 0 && inv != null)
        {
            inv.DamageTool(PlayerInventory.HOTBAR_START + HeldSlot(), damage);
        }

        return false;
    }

    private static int HeldSlot() => GameContext.Current.Hotbar?.SelectedSlotIndex ?? 0;
}
