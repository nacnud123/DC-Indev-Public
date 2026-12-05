using DCI.GameEntity;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Utils;

namespace DCI.Items;

public class ItemDye : Item
{
    private readonly ItemType mType;
    private readonly int mColorIndex;
    private readonly TextureCoords mCoords;

    /// <summary>The dye's Items.png tile; dyes sit on row 8 in WoolColor order, so tileX is normally the colour index</summary>
    public ItemDye(ItemType type, int colorIndex, int tileX, int tileY)
    {
        mType = type;
        mColorIndex = colorIndex;
        mCoords = UvHelper.FromTileCoords(tileX, tileY);
    }

    public override ItemType Type => mType;
    public override string Name => mType.ToString().Replace("Dye", " Dye");
    public override TextureCoords ItemCoords => mCoords;
    public override int MaxStackSize => 64;

    public override bool OnUseOnEntity(World world, Entity target)
    {
        if (target is not Sheep sheep || sheep.IsSheared || (int)sheep.SheepWoolColor == mColorIndex)
            return false;

        sheep.SheepWoolColor = (Sheep.WoolColor)mColorIndex;
        return true;
    }
}