using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Interaction;

public class BlockLadder : Block
{
    public override MeshShape MeshShape => MeshShape.Ladder;

    public override (Vector3 Min, Vector3 Max) GetBounds(World world, int x, int y, int z) =>
        Box(GetLocalBounds(Facing(world.GetMetadata(x, y, z))));

    public override BlockType Type => BlockType.Ladder;
    public override string Name => "Ladder";
    public override RenderingType RenderType => RenderingType.Flat;

    public override bool IsSolid => false;
    public override int LightOpacity => 0;
    public override float Hardness => .4f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Wooden;
    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(BlockType.Ladder);

    public override TextureCoords SideTextureCoords => UvHelper.FromTileCoords(1, 7);
    public override TextureCoords InventoryTextureCoords => SideTextureCoords;

    /// <summary>Wall facing, same convention BlockTorch/BlockLever placement already uses: 1=North, 2=South, 3=East, 4=West</summary>
    public static int Facing(int meta) => meta & 7;

    public static (float x0, float y0, float z0, float x1, float y1, float z1) GetLocalBounds(int facing)
    {
        const float THICK = 1f / 16f;
        return facing switch
        {
            1 => (0f, 0f, 0f, 1f, 1f, THICK),
            2 => (0f, 0f, 1f - THICK, 1f, 1f, 1f),
            3 => (1f - THICK, 0f, 0f, 1f, 1f, 1f),
            _ => (0f, 0f, 0f, THICK, 1f, 1f),
        };
    }
}
