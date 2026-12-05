using DCI.GameEntity;
using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

public class BlockMireSand : Block
{
    private const float SURFACE_HEIGHT = 0.875f;

    public override BlockType Type => BlockType.MireSand;
    public override string Name => "Mire Sand";
    public override float Hardness => 0.5f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Sand;
    public override ToolType PreferredTool => ToolType.Shovel;
    public override float WalkSpeedMultiplier => 0.4f;

    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(10, 4);
    public override TextureCoords SideTextureCoords => TopTextureCoords;
    public override TextureCoords BottomTextureCoords => TopTextureCoords;

    public override void AddCollisionBoxes(World world, int x, int y, int z, List<Aabb> into) =>
        into.Add(new Aabb(new Vector3(x, y, z), new Vector3(x + 1, y + SURFACE_HEIGHT, z + 1)));
}
