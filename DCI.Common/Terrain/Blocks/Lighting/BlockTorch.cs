using DCI.Core;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

/// <summary>Torch: metadata 0 stands on the ground, 1 to 4 is mounted on a wall facing north, south, east, west</summary>
public class BlockTorch : Block
{
    public override (Vector3 Min, Vector3 Max) GetBounds(World world, int x, int y, int z) =>
        world.GetMetadata(x, y, z) is var meta and > 0 ? GetWallTorchBounds(meta - 1) : (BoundsMin, BoundsMax);

    private const float OFFSET = 7f / 16f;
    private const float SIZE = 2f / 16f;
    private const float HEIGHT = 10f / 16f;

    public override BlockType Type => BlockType.Torch;
    public override string Name => "Torch";
    public override RenderingType RenderType => RenderingType.Torch;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Wooden;

    public override bool IsSolid => false;
    public override int LightOpacity => 0;

    public override int LightEmission => 14;

    public override Vector3 LightEmissionColor => new(1.0f, 0.7f, 0.4f);
    public override float Hardness => 0.0f;
    public override bool SuffocatesBeneath => true;
    public override bool NeedsSupportBelow => true;

    public override Vector3 BoundsMin => new(OFFSET, 0, OFFSET);
    public override Vector3 BoundsMax => new(OFFSET + SIZE, HEIGHT, OFFSET + SIZE);

    public static (Vector3 min, Vector3 max) GetWallTorchBounds(int facing) => facing switch
    {
        0 => (new(6f / 16f, 3f / 16f, 0f), new(10f / 16f, 13f / 16f, 6f / 16f)),
        1 => (new(6f / 16f, 3f / 16f, 10f / 16f), new(10f / 16f, 13f / 16f, 1f)),
        2 => (new(10f / 16f, 3f / 16f, 6f / 16f), new(1f, 13f / 16f, 10f / 16f)),
        3 => (new(0f, 3f / 16f, 6f / 16f), new(6f / 16f, 13f / 16f, 10f / 16f)),
        _ => (new(OFFSET, 0, OFFSET), new(OFFSET + SIZE, HEIGHT, OFFSET + SIZE))
    };

    public override TextureCoords TopTextureCoords => UvHelper.FromPartialTile(2, 7, 7, 7, 2, 2);
    public override TextureCoords BottomTextureCoords => UvHelper.FromPartialTile(2, 7, 7, 0, 2, 2);
    public override TextureCoords SideTextureCoords => UvHelper.FromPartialTile(2, 7, 7, 0, 2, 10);
    public override TextureCoords InventoryTextureCoords => UvHelper.FromTileCoords(2, 7);

    public override void RandomDisplayTick(World world, int x, int y, int z, Random random)
    {
        int meta = world.GetMetadata(x, y, z);
        var particles = GameContext.Current?.ParticleSystem;
        if (particles == null)
            return;

        var head = new Vector3(x, y, z) + ChunkMeshBuilder.TorchFlameOffset(meta == 0 ? -1 : meta - 1);
        particles.SpawnFlameParticle(head);
        // SpawnSmokeParticle takes a block origin and adds the standing torch's tip itself
        particles.SpawnSmokeParticle(head - ChunkMeshBuilder.TorchFlameOffset(-1));
    }

    /// <summary>Torches can't be attached to glass, even though glass is otherwise solid enough to support other blocks</summary>
    public override bool CanBlockSupport(BlockType beneath) => beneath != BlockType.Glass;
}