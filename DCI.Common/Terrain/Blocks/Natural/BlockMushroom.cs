using DCI.GameEntity;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

public class BlockMushroom : Block
{
    private readonly BlockType mType;
    private readonly string mName;
    private readonly TextureCoords mTex;
    private readonly BlockBreakMaterial mMaterial;

    public BlockMushroom(BlockType type, string name, int tileX, int tileY, BlockBreakMaterial material)
    {
        mType = type;
        mName = name;
        mTex = UvHelper.FromTileCoords(tileX, tileY);
        mMaterial = material;
    }

    public override BlockType Type => mType;
    public override string Name => mName;
    public override RenderingType RenderType => RenderingType.Cross;
    public override bool IsSolid => false;
    public override bool IsReplaceable => true;
    public override int LightOpacity => 0;
    public override float Hardness => 0f;
    public override bool IsFlamable => true;
    public override bool SuffocatesBeneath => true;
    public override bool NeedsSupportBelow => true;
    public override bool TicksRandomly => true;
    public override BlockBreakMaterial BreakMaterial => mMaterial;
    public override TextureCoords TopTextureCoords => mTex;
    public override TextureCoords SideTextureCoords => mTex;
    public override TextureCoords BottomTextureCoords => mTex;

    public override bool CanBlockSupport(BlockType beneath) => BlockRegistry.Get(beneath).BlocksLight;

    public static bool DarkEnough(World world, int x, int y, int z) =>
        Math.Max(world.GetSkyLight(x, y, z), world.GetBlockLight(x, y, z)) < 13;

    public override void RandomTick(World world, int x, int y, int z, Random random)
    {
        if (!DarkEnough(world, x, y, z))
        {
            if (GetDrop(0) is { } drop)
            {
                DroppedItemEntity.SpawnEach(world, new Vector3(x + 0.5f, y + 0.5f, z + 0.5f), drop);
            }
            world.SetBlock(x, y, z, BlockType.Air);
            return;
        }

        if (random.Next(100) != 0)
            return;

        int nx = x + random.Next(3) - 1, ny = y + random.Next(2) - random.Next(2), nz = z + random.Next(3) - 1;
        if (world.GetBlock(nx, ny, nz) == BlockType.Air && CanBlockSupport(world.GetBlock(nx, ny - 1, nz)) &&
            DarkEnough(world, nx, ny, nz))
        {
            world.SetBlock(nx, ny, nz, mType);
        }
    }
}