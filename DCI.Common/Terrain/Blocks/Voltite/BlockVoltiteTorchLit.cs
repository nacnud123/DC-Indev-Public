using DCI.Core;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Voltite;

public class BlockVoltiteTorchLit : BlockVoltiteTorch
{
    public override BlockType Type => BlockType.VoltiteTorchLit;
    public override string Name => "Voltite Torch";
    protected override bool IsLit => true;
    public override int LightEmission => 7;
    public override Vector3 LightEmissionColor => new(0.25f, 1.0f, 0.35f);
    
    public override TextureCoords TopTextureCoords => UvHelper.FromPartialTile(2, 8, 7, 7, 2, 2);
    public override TextureCoords SideTextureCoords => UvHelper.FromPartialTile(2, 8, 7, 0, 2, 10);
    
    public override TextureCoords BottomTextureCoords => UvHelper.FromPartialTile(2, 8, 7, 0, 2, 2);

    private static readonly Vector3[] WallParticleOffsets =
    [
        new(0f, 0f, -0.25f),
        new(0f, 0f,  0.25f),
        new(0.25f, 0f, 0f),
        new(-0.25f, 0f, 0f)
    ];

    public override void RandomDisplayTick(World world, int x, int y, int z, Random random)
    {
        int meta = world.GetMetadata(x, y, z);
        var offset = meta == 0 ? Vector3.Zero : WallParticleOffsets[meta - 1];
        GameContext.Current?.ParticleSystem?.SpawnVoltiteSparkParticle(new Vector3(x, y, z) + offset);
    }
}