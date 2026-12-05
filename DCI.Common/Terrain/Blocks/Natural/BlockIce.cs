using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

public class BlockIce : Block
{
    public override MeshShape MeshShape => MeshShape.Ice;

    public override BlockType Type => BlockType.Ice;
    public override string Name => "Ice";
    public override float Hardness => 0.5f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Glass;
    public override int LightOpacity => 3;
    public override bool TicksRandomly => true;
    public override ItemStack? GetDrop(byte metadata) => null;
    public override float Slipperiness => .98f;

    public override TextureCoords SideTextureCoords => UvHelper.FromTileCoords(10, 0);
    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(10, 0);

    public override void RandomTick(World world, int x, int y, int z, Random rng)
    {
        if (world.GetBlockLight(x, y, z) <= 11 - LightOpacity)
            return;
        
        world.SetBlock(x, y, z, BlockRegistry.IsSolid(world.GetBlock(x, y - 1, z)) ? BlockType.Water : BlockType.Air);
        world.SetChunkAsModified(x, y, z);
    }
}