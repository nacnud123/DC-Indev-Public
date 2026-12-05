using DCI.GameEntity;
using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Food;

public class BlockCake : Block
{
    public override MeshShape MeshShape => MeshShape.Cake;

    public override (Vector3 Min, Vector3 Max) GetBounds(World world, int x, int y, int z) =>
        Box(GetLocalBounds(world.GetMetadata(x, y, z)));

    public override void AddCollisionBoxes(World world, int x, int y, int z, List<Aabb> into)
    {
        var (min, max) = GetBounds(world, x, y, z);
        into.Add(new Aabb(new Vector3(x, y, z) + min, new Vector3(x, y, z) + max));
    }

    public override BlockType Type => BlockType.Cake;
    public override string Name => "Cake";
    public override RenderingType RenderType => RenderingType.Flat;
    public override bool IsSolid => false;
    public override bool NeedsSupportBelow => true;
    public override int LightOpacity => 0;
    public override float Hardness => .5f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Wool;

    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(5, 9);
    public override TextureCoords SideTextureCoords => UvHelper.FromTileCoords(6, 9);
    public override TextureCoords BottomTextureCoords => UvHelper.FromTileCoords(8, 9);

    public static TextureCoords EatenSideTextureCoords => UvHelper.FromTileCoords(7, 9);

    public override ItemStack? GetDrop(byte metadata) => null;

    public const int MAX_BITES = 6;
    private const int HEALTH_PER_SLCIE = 3;

    public static (float x0, float y0, float z0, float x1, float y1, float z1) GetLocalBounds(int meta)
    {
        float eaten = Math.Clamp(meta, 0, MAX_BITES - 1) * 2f / 16f;
        return (1f / 16f + eaten, 0f, 1f / 16f, 15f / 16f, 8f / 16f, 15f / 16f);
    }

    public override Vector3 BoundsMin => new(1f / 16f, 0f, 1f / 16f);
    public override Vector3 BoundsMax => new(15f / 16f, 8f / 16f, 15f / 16f);

    public override bool OnRightClick(World world, int x, int y, int z)
    {
        var player = GameContext.Current.GetPlayer;
        if (player == null)
            return true;

        player.Heal(HEALTH_PER_SLCIE);
        GameContext.Current.AudioManager.PlayMunchSound();

        int bites = world.GetMetadata(x, y, z) + 1;
        if (bites >= MAX_BITES)
        {
            world.SetBlock(x, y, z, BlockType.Air);
        }
        else
        {
            world.SetMetadata(x, y, z, (byte)bites);
        }
        
        world.SetChunkAsModified(x, y, z);
        return true;
    }
}