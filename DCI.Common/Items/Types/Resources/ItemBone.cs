using DCI.Core;
using DCI.GameEntity;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Utils;

namespace DCI.Items;

public class ItemBone : Item
{
    public override ItemType Type => ItemType.Bone;
    public override string Name => "Bone";
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(15, 5);
    public override int MaxStackSize => 64;

    public override bool OnUseOnEntity(World world, Entity target) =>
        target is Wolf { IsAlive: true } wolf && wolf.OnBoneFed(GameContext.Current.GetPlayer);
}
