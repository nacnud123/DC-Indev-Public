using DCI.GameEntity;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks.Interaction;
using DCI.Utils;

namespace DCI.Items;

public class ItemMinecart : Item
{
    private readonly ItemType mType;
    private readonly string mName;
    private readonly MinecartEntity.CartKind mKind;
    private readonly TextureCoords mCoords;

    public ItemMinecart() : this(ItemType.Minecart, "Minecart", MinecartEntity.CartKind.Empty,
        UvHelper.FromTileCoords(11, 3))
    {
    }

    public ItemMinecart(ItemType type, string name, MinecartEntity.CartKind kind, TextureCoords coords)
    {
        mType = type;
        mName = name;
        mKind = kind;
        mCoords = coords;
    }
    
    
    public override ItemType Type => mType;
    public override string Name => mName;
    public override TextureCoords ItemCoords => mCoords;
    public override int MaxStackSize => 1;
    
    public override bool OnUse(World world, Vector3i blockPos, Vector3i? placePos)
    {
        var block = world.GetBlock(blockPos.X, blockPos.Y, blockPos.Z);
        if (!BlockRail.IsRailBlock(block))
            return false;

        world.AddEntity(new MinecartEntity(new Vector3(blockPos.X + .5f, blockPos.Y + .3f, blockPos.Z + .5f), mKind));
        return true;
    }
}