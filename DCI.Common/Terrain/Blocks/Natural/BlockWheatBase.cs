using DCI.Core;
using DCI.Items;
using DCI.Rendering;

namespace DCI.Terrain.Blocks;

public abstract class BlockWheatBase : Block
{
    public abstract int Stage { get; }
    public abstract BlockType NextStage { get; }

    public override string Name => "Wheat";
    public override RenderingType RenderType => RenderingType.Cross;
    public override bool IsSolid => false;
    public override bool IsReplaceable => false;
    public override bool ShowInInventory => false;
    public override bool NeedsSupportBelow => true;
    public override bool HasCrossOffset => false;
    public override float Hardness => 0f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Grass;
    public override int LightOpacity => 0;
    public override bool TicksRandomly => Stage < 4;

    private static readonly float[] StageHeights = [2f / 16f, 6f / 16f, 11f / 16f, 14f / 16f, 15f / 16f];

    public override Vector3 BoundsMax => new(1f, StageHeights[Math.Clamp(Stage, 0, StageHeights.Length - 1)], 1f);

    public override List<BlockType> BlocksThatCanSupport =>
        new List<BlockType>() { BlockType.Farmland };

    public override void RandomTick(World world, int x, int y, int z, Random random)
    {
        var below = world.GetBlock(x, y - 1, z);
        if (below != BlockType.Farmland)
        {
            world.SetBlock(x, y, z, BlockType.Air);
            world.SetChunkAsModified(x, y, z);
            SpawnDrop(world, x, y, z, ItemStack.FromItem(ItemType.Seeds));
            return;
        }

        if (random.Next(3) == 0)
        {
            world.SetBlock(x, y, z, NextStage);
            world.SetChunkAsModified(x, y, z);
        }
    }

    public override ItemStack? GetDrop(byte metadata)
    {
        return ItemStack.FromItem(ItemType.Seeds);
    }

    protected void SpawnDrop(World world, int x, int y, int z, ItemStack stack)
    {
        var rng = GameContext.Current.GameRandom;
        float sx = x + (float)rng.NextDouble() * 0.7f + 0.15f;
        float sy = y + (float)rng.NextDouble() * 0.3f + 0.1f;
        float sz = z + (float)rng.NextDouble() * 0.7f + 0.15f;
        world.AddEntity(new GameEntity.DroppedItemEntity(
            new Vector3(sx, sy, sz), stack));
    }
}
