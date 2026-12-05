using DCI.Core;
using DCI.GameEntity;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Utils;

namespace DCI.Items;

public class ItemShears : Item
{
    public override ItemType Type => ItemType.Shears;
    public override string Name => "Shears";
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(15, 0);
    public override ToolType ToolType => ToolType.Misc;
    public override int MaxDurability => 238;

    public override bool OnUseOnEntity(World world, Entity target)
    {
        if (target is not Sheep sheep || sheep.IsSheared)
            return false;

        sheep.Shear();
        int count = GameContext.Current.GameRandom.Next(1, 4);
        DroppedItemEntity.SpawnEach(world, sheep.Position, ItemStack.FromBlock(BlockType.Wool, count, (byte)sheep.SheepWoolColor));
        return true;
    }
}