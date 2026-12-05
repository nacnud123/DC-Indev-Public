using DCI.Items;
using DCI.Rendering;
using DCI.Terrain.Voltite;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Voltite;

public class BlockVoltiteWire : Block
{
    public override MeshShape MeshShape => MeshShape.Wire;

    public override BlockType Type => BlockType.VoltiteWire;
    public override string Name => "Voltite Dust";
    public override bool ShowInInventory => false;
    public override RenderingType RenderType => RenderingType.Flat;
    public override bool IsSolid => false;
    public override bool NeedsSupportBelow => true;
    public override float Hardness => 0f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Stone;
    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromItem(ItemType.VoltiteDust);
    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(0, 8);
    
    public override bool UsesItemAtlas => true;
    public override TextureCoords ItemIconTextureCoords => UvHelper.FromTileCoords(8, 5);
    
    public override bool IsTransparent => true;
    public override int LightOpacity => 0;

    public override Vector3 BoundsMax => new(1f, 1f / 16f, 1f);
    /// <summary>TickRate defaults to 0 (never scheduled); without this override, power would never propagate</summary>
    public override int TickRate => 1;

    public override void ScheduledTick(World world, int x, int y, int z, Random random)
    {
        VoltiteEngine.UpdateNetwork(world, x, y, z);
    }
}