using DCI.GameEntity;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Utils;

namespace DCI.Items;

public class ItemSaddle : Item
{
    public override ItemType Type => ItemType.Saddle;
    public override string Name => "Saddle";
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(15, 1);
    public override int MaxStackSize => 1;

    public override bool OnUseOnEntity(World world, Entity target)
    {
        if (target is not Pig { IsAlive: true, IsSaddled: false } pig)
            return false;

        pig.IsSaddled = true;
        return true;
    }
}