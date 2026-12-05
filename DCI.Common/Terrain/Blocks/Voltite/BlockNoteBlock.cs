using DCI.Core;
using DCI.Items;
using DCI.Net;
using DCI.Rendering;
using DCI.Terrain.Voltite;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Voltite;

public class BlockNoteBlock : Block
{
    public override BlockType Type => BlockType.NoteBlock;
    public override string Name => "Note Block";
    public override float Hardness => 0.8f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Wooden;
    public override ToolType PreferredTool => ToolType.Axe;
    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(9, 5);
    public override TextureCoords SideTextureCoords => UvHelper.FromTileCoords(11, 5);
    public override TextureCoords BottomTextureCoords => SideTextureCoords;
    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(BlockType.NoteBlock);

    public override int TickRate => 1;

    // NOTE: If I ever want to move this up I would need to store it as a block entity.
    public const int MAX_NOTE = 15;
    
    public static int InstrumentFor(BlockType below) => below switch
    {
        BlockType.Stone or BlockType.CobbleStone or BlockType.MossyCobblestone or BlockType.Bricks
            or BlockType.Obsidian or BlockType.Emberstone or BlockType.Sandstone => 1,
        BlockType.Sand or BlockType.Gravel or BlockType.MireSand => 2,
        BlockType.Glass => 3,
        BlockType.Wood or BlockType.Planks or BlockType.Bookcase or BlockType.NoteBlock
            or BlockType.WorkBench or BlockType.Chest or BlockType.Jukebox => 4,
        _ => 0,
    };

    public static bool CanPlay(World world, int x, int y, int z) => world.GetBlock(x, y + 1, z) == BlockType.Air;

    public override bool OnRightClick(World world, int x, int y, int z)
    {
        int note = (world.GetMetadata(x, y, z) + 1) % (MAX_NOTE + 1);
        world.SetMetadata(x, y, z, (byte)note);
        world.SetChunkAsModified(x, y, z);
        Play(world, x, y, z);
        return true;
    }

    private static readonly Dictionary<(int, int, int), bool> sLastPowered = new();

    public override void ScheduledTick(World world, int x, int y, int z, Random random)
    {
        var key = (x, y, z);
        bool powered = VoltiteEngine.IsPositionPowered(world, x, y, z);
        bool was = sLastPowered.TryGetValue(key, out var lp) && lp;
        
        if(powered == was)
            return;

        sLastPowered[key] = powered;
        if (powered)
        {
            Play(world, x, y, z);
        }
    }

    public override void OnRemoved(World world, int x, int y, int z) => sLastPowered.Remove((x, y, z));

    private static void Play(World world, int x, int y, int z)
    {
        if(!CanPlay(world, x, y, z))
            return;

        int note = world.GetMetadata(x, y, z);
        int instrument = InstrumentFor(world.GetBlock(x, y - 1, z));
        GameContext.Current.PlayEffect(EffectId.NoteBlock, new Vector3i(x, y, z), (instrument << 8) | note);
    }
}