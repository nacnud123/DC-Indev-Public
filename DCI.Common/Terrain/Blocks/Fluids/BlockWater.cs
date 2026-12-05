using DCI.Net;

using DCI.Core;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

/// <summary>Water: flows like BlockFluid, faster than lava, reaches 7 blocks, and forms infinite sources</summary>
public class BlockWater : BlockFluid
{
    public override BlockType Type => BlockType.Water;
    public override string Name => "Water";

    public override int LightOpacity => 3;
    public override bool ShowInInventory => true;

    public override int TickRate => 5;

    protected override int DecayPerBlock => 1;
    protected override bool FormsInfiniteSources => true;
    protected override BlockType OpposingFluid => BlockType.Lava;

    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(0, 9);
    public override TextureCoords BottomTextureCoords => TopTextureCoords;
    public override TextureCoords SideTextureCoords => TopTextureCoords;

    /// <summary>One in this many display ticks of a flowing block asks for a gurgle; the client's gap between gurgles keeps a big river from piling them up</summary>
    private const int FLOW_SOUND_ONE_IN = 16;

    public override void RandomDisplayTick(World world, int x, int y, int z, Random random)
    {
        if (random.Next(FLOW_SOUND_ONE_IN) != 0)
            return;

        int meta = world.GetMetadata(x, y, z);
        if (meta > 0)
        {
            GameContext.Current?.PlayEffect(EffectId.WaterFlow, new Vector3i(x, y, z), 0);
        }
    }

    protected override void OnMeetOpposingFluid(World world, int x, int y, int z)
    {
        bool isSource = world.GetMetadata(x, y, z) == 0;

        world.SetBlock(x, y, z, isSource ? BlockType.Obsidian : BlockType.CobbleStone);
        world.SetMetadata(x, y, z, 0);

        // An effect, not PlayAudio: it fades with distance, and a server sends it to nearby players
        GameContext.Current?.PlayEffect(EffectId.Extinguish, new Vector3i(x, y, z), 0);
    }

    protected override void OnWashAway(World world, int x, int y, int z, BlockType washedAway)
    {
        if (washedAway == BlockType.Fire)
        {
            GameContext.Current?.PlayEffect(EffectId.Extinguish, new Vector3i(x, y, z), 0);
        }
    }
}
