using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Voltite;

public class BlockJukebox : Block
{
    public override BlockType Type => BlockType.Jukebox;
    public override string Name => "Jukebox";
    public override float Hardness => 2.0f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Wooden;
    public override ToolType PreferredTool => ToolType.Axe;
    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(10, 5);
    public override TextureCoords SideTextureCoords => UvHelper.FromTileCoords(11, 5);
    public override TextureCoords BottomTextureCoords => SideTextureCoords;
    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(BlockType.Jukebox);

    public override bool OnRightClick(World world, int x, int y, int z)
    {
        int track = world.GetMetadata(x, y, z);

        if (track != 0)
        {
            Eject(world, x, y, z, track);
            return true;
        }

        var stack = GameContext.Current.Hotbar?.GetSelectedStack();
        if (stack is not { IsBlock: false } held || ItemRecord.TrackOf(held.Item) is not (> 0 and var id))
            return false;
        
        world.SetMetadata(x, y, z, (byte)id);
        world.SetChunkAsModified(x, y, z);

        var inv = GameContext.Current.PlayerInventory;
        var hotbar = GameContext.Current.Hotbar;
        if(inv != null && hotbar != null && !GameContext.Current.IsCreative)
        {
            inv.ConsumeOne(PlayerInventory.HOTBAR_START + hotbar.SelectedSlotIndex);
        }
        
        GameContext.Current.PlayEffect(EffectId.PlayRecord, new Vector3i(x, y, z), id);
        return true;
    }

    public override void OnRemoved(World world, int x, int y, int z, byte oldMetadata)
    {
        if (oldMetadata != 0)
        {
            SpawnRecord(world, x, y, z, oldMetadata);
            GameContext.Current.PlayEffect(EffectId.PlayRecord, new Vector3i(x, y, z), 0);
        }
    }

    private static void Eject(World world, int x, int y, int z, int track)
    {
        world.SetMetadata(x, y, z, 0);
        world.SetChunkAsModified(x, y, z);
        SpawnRecord(world, x, y, z, track);
        GameContext.Current.PlayEffect(EffectId.PlayRecord, new Vector3i(x, y, z), 0);
    }

    private static void SpawnRecord(World world, int x, int y, int z, int track)
    {
        var item = ItemRecord.ItemFor(track);
        if(item != ItemType.None)
        {
            world.AddEntity(new DroppedItemEntity(new Vector3(x + 0.5f, y + 1.1f, z + .5f), ItemStack.FromItem(item)));
        }
    }
}