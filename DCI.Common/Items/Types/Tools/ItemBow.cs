
using DCI.Core;
using DCI.GameEntity;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Utils;

namespace DCI.Items;

/// <summary>Derives from Item, not ItemTool, since a bow has fixed durability rather than a tier.</summary>
public class ItemBow : Item
{
    public override ItemType Type => ItemType.Bow;
    public override string Name => "Bow";
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(11, 0);
    public override ToolType ToolType => ToolType.Bow;
    public override int MaxDurability => 384;
    public override int MaxStackSize => 1;

    public override bool SkipBlockRaycast => true;

    public override bool OnUse(World world, Vector3i blockPos, Vector3i? placePos)
    {
        var inv = GameContext.Current.PlayerInventory;
        var player = GameContext.Current.GetPlayer;

        if (inv == null || player == null)
            return false;

        int arrowSlot = inv.FindItem(ItemType.Arrow);
        if (arrowSlot == -1)
            return false;

        inv.ConsumeOne(arrowSlot);
        world.AddEntity(new ArrowEntity(player));
        GameContext.Current.AudioManager.PlayAudio("Resources/Audio/Bow/BowRelease.ogg", GameContext.Current.AudioManager.SfxVol);
        return true;
    }
}
