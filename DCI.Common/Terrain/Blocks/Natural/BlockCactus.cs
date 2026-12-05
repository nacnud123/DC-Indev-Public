using DCI.GameEntity;
using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

public class BlockCactus : Block
{
    public override MeshShape MeshShape => MeshShape.Cactus;

    public override BlockType Type => BlockType.Cactus;
    public override string Name => "Cactus";
    public override float Hardness => 0.4f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Grass;
    public override bool IsTransparent => true;
    public override int LightOpacity => 0;

    public override Vector3 BoundsMin => new(1f / 16f, 0f, 1f / 16f);
    public override Vector3 BoundsMax => new(15f / 16f, 1f, 15f / 16f);
    public override bool TicksRandomly => true;
    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(BlockType.Cactus);

    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(8, 3);
    public override TextureCoords SideTextureCoords => UvHelper.FromTileCoords(9, 3);
    public override TextureCoords BottomTextureCoords => UvHelper.FromTileCoords(10, 3);

    public override bool CanBlockSupport(BlockType beneath) => beneath is BlockType.Sand or BlockType.Cactus;

    public override bool NeedsSupportBelow => true;

    public override void OnEntityCollided(World world, int x, int y, int z, Entity entity)
    {
        if (entity is DroppedItemEntity item)
        {
            item.TakeDamage(1);
        }
        else
        {
            entity.AttackFrom(null, 1);
        }
    } 

    public override void RandomTick(World world, int x, int y, int z, Random random)
    {
        bool crowded = world.GetBlock(x - 1, y, z) != BlockType.Air || world.GetBlock(x + 1, y, z) != BlockType.Air ||
                       world.GetBlock(x, y, z - 1) != BlockType.Air || world.GetBlock(x, y, z + 1) != BlockType.Air;

        if (crowded)
        {
            GameContext.Current?.ParticleSystem?.SpawnBlockBreakParticles(new Vector3(x, y, z), Type);
            world.SetBlock(x, y, z, BlockType.Air);
            return;
        }

        int height = 1;
        while (world.GetBlock(x, y - height, z) == BlockType.Cactus)
        {
            height++;
        }

        if (height < 3 && world.GetBlock(x, y + 1, z) == BlockType.Air && random.Next(16) == 0)
        {
            world.SetBlock(x, y + 1, z, BlockType.Cactus);
            world.SetChunkAsModified(x, y + 1, z);
        }
    }
}