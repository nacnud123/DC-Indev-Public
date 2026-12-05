using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Voltite;

public class BlockVoltiteTorchOff : BlockVoltiteTorch
{
    public override BlockType Type => BlockType.VoltiteTorchOff;
    public override string Name => "Voltite Torch";
    protected override bool IsLit => false;
    public override int LightEmission => 0;

    public override bool ShowInInventory => false;
    public override TextureCoords TopTextureCoords => UvHelper.FromPartialTile(3, 8, 7, 7, 2, 2);
    public override TextureCoords SideTextureCoords => UvHelper.FromPartialTile(3, 8, 7, 0, 2, 10);
    
    public override TextureCoords BottomTextureCoords => UvHelper.FromPartialTile(3, 8, 7, 0, 2, 2);
}