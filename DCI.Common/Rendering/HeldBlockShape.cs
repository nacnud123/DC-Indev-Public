using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.Rendering;

/// <summary>Block shapes shared by the inventory icon, first person hand and item mesh renderers.</summary>
public static class HeldBlockShape
{
    public const int TOP = 1, BOTTOM = 2, FRONT = 4, BACK = 8, RIGHT = 16, LEFT = 32, ALL = 63;

    public static bool IsBoxShaped(Block block) =>
        block.RenderType is RenderingType.Normal or RenderingType.Slab
        || block.Type is BlockType.StoneButton or BlockType.StonePlate or BlockType.WoodPlate;

    private const float IN = 1f / 16f;

    public static readonly (int Face, Vector3 Min, Vector3 Max)[] CactusFaces =
    [
        (TOP | BOTTOM, Vector3.Zero, Vector3.One),
        (FRONT, Vector3.Zero, new Vector3(1f, 1f, 1f - IN)),
        (BACK, new Vector3(0f, 0f, IN), Vector3.One),
        (RIGHT, Vector3.Zero, new Vector3(1f - IN, 1f, 1f)),
        (LEFT, new Vector3(IN, 0f, 0f), Vector3.One),
    ];

    public static (TextureCoords Top, TextureCoords Bottom, TextureCoords Front, TextureCoords Back, TextureCoords Right, TextureCoords Left)
        FaceTextures(Block b, byte metadata)
    {
        var top = b.GetTopTexture(metadata);
        var side = b.GetSideTexture(metadata);
        var plainSide = b.SideTextureCoords;
        TextureCoords Side(TextureCoords own) => Same(own, plainSide) ? side : own;

        var bottom = Same(b.BottomTextureCoords, b.TopTextureCoords) ? top : b.BottomTextureCoords;
        return (top, bottom, Side(b.FrontTextureCoords), Side(b.BackTextureCoords), Side(b.RightTextureCoords), Side(b.LeftTextureCoords));
    }

    /// <summary>TextureCoords is a class and most blocks build a new one per call, so compare the rectangles</summary>
    private static bool Same(TextureCoords a, TextureCoords b) => a.TopLeft == b.TopLeft && a.BottomRight == b.BottomRight;

    private static readonly Vector3 LeafTint = new(0.36f, 0.68f, 0.19f);

    public static Vector3 Tint(BlockType type, byte metadata) => type switch
    {
        BlockType.Wool => WoolColorTable.Get(metadata),
        BlockType.Leaves => LeafTint,
        _ => Vector3.One,
    };
}
