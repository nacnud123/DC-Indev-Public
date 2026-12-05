using System.Collections;
using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

/// <summary>Decorative grass tuft; unlike most decoration blocks it has a chance to drop seeds when removed</summary>
public class BlockGrassTuft : Block
{
    public const byte FERN = 2;
    
    public override BlockType Type => BlockType.GrassTuft;
    public override string Name => "Grass Tuft";
    public override RenderingType RenderType => RenderingType.Cross;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Grass;
    public override bool IsFlamable => true;
    public override bool IsSolid => false;
    public override bool IsReplaceable => true;
    public override float Hardness => 0.0f;
    public override ItemStack? GetDrop(byte metadata) => null;
    public override int LightOpacity => 0;
    public override bool SuffocatesBeneath => true;
    public override bool NeedsSupportBelow => true;
    public override List<BlockType> BlocksThatCanSupport => [BlockType.Grass, BlockType.Dirt];

    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(11, 2);
    public override TextureCoords BottomTextureCoords => TopTextureCoords;
    public override TextureCoords SideTextureCoords => TopTextureCoords;

    public override void OnRemoved(World world, int x, int y, int z)
    {
        if (world.ServerDrivenBlockTicks)
            return;

        if (GameContext.Current.GameRandom.Next(5) == 0)
        {
            int seedCount = GameContext.Current.GameRandom.Next(1, 4);

            for (int i = 0; i < seedCount; i++)
            {
                var rng = GameContext.Current.GameRandom;
                float sx = x + (float)rng.NextDouble() * 0.7f + 0.15f;
                float sy = y + (float)rng.NextDouble() * 0.3f + 0.1f;
                float sz = z + (float)rng.NextDouble() * 0.7f + 0.15f;
                world.AddEntity(new GameEntity.DroppedItemEntity(
                    new Vector3(sx, sy, sz), ItemStack.FromItem(ItemType.Seeds)));
            }
        }
    }

    public override TextureCoords GetTopTexture(byte metadata) =>
        metadata == FERN ? UvHelper.FromTileCoords(12, 2) : TopTextureCoords;

    public override TextureCoords GetSideTexture(byte metadata) =>
        metadata == FERN ? UvHelper.FromTileCoords(12, 2) : SideTextureCoords;
}
