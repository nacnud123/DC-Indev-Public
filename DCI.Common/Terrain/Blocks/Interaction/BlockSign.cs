using DCI.BlockEntities;
using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Interaction;

public class BlockSign : Block
{
    public override BlockType Type => BlockType.Sign;
    public override int MaxStackSize => 1;
    public override string Name => "Sign";
    public override RenderingType RenderType => RenderingType.Flat;
    public override bool IsSolid => false;
    public override float Hardness => 1f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Wooden;
    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(BlockType.Sign);

    public override bool UsesItemAtlas => true;
    public override TextureCoords ItemIconTextureCoords => UvHelper.FromTileCoords(3, 7);

    public override int LightOpacity => 0;

    /// <summary>Metadata is a 16 step rotation (22.5 degrees each), which is why wall signs are their own type</summary>
    public static float RotationRadians(int meta) => (meta & 15) * (MathF.PI / 8f);

    public override void OnPlaced(World world, int x, int y, int z) =>
        BlockEntityManager.GetOrCreateSign(new Vector3i(x, y, z));

    public override bool OnRightClick(World world, int x, int y, int z)
    {
        var pos = new Vector3i(x, y, z);
        BlockEntityManager.GetOrCreateSign(pos);
        GameContext.Current.OpenSignEdit(pos);

        return true;
    }
}
