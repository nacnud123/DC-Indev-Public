using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

/// <summary>One block of a huge mushroom; metadata says which faces show cap, stem or pores</summary>
public class BlockHugeMushroom : Block
{
    public const byte PORES = 0, CAP_TOP_ONLY = 5, STEM = 10;

    private static readonly TextureCoords BrownCap = UvHelper.FromTileCoords(0, 12);
    private static readonly TextureCoords RedCap = UvHelper.FromTileCoords(1, 12);
    private static readonly TextureCoords Stem = UvHelper.FromTileCoords(2, 12);
    private static readonly TextureCoords Pores = UvHelper.FromTileCoords(3, 12);

    private readonly bool mIsRed;

    public BlockHugeMushroom(bool red) => mIsRed = red;

    public override BlockType Type => mIsRed ? BlockType.HugeRedMushroom : BlockType.HugeBrownMushroom;
    public override string Name => mIsRed ? "Red Mushroom Block" : "Brown Mushroom Block";
    public override float Hardness => .2f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Wooden;
    public override ToolType PreferredTool => ToolType.Axe;

    private TextureCoords Cap => mIsRed ? RedCap : BrownCap;

    public override TextureCoords TopTextureCoords => Cap;
    public override TextureCoords SideTextureCoords => Cap;
    public override TextureCoords BottomTextureCoords => Pores;

    public TextureCoords FaceTexture(byte meta, int dx, int dy, int dz)
    {
        if (meta == STEM)
            return dy != 0 ? Pores : Stem;

        if (meta is PORES or > 9 || dy < 0)
            return Pores;

        if (dy > 0)
            return Cap;

        // 1-9 is a 3x3 grid seen from above: column west..east, row north..south
        int col = (meta - 1) % 3, row = (meta - 1) / 3;
        bool cap = (dx < 0 && col == 0) || (dx > 0 && col == 2) || (dz < 0 && row == 0) || (dz > 0 && row == 2);
        return cap ? Cap : Pores;
    }

    public override ItemStack? GetDrop(byte metadata)
    {
        int n = Math.Max(0, GameContext.Current.GameRandom.Next(10) - 7);
        return n == 0 ? null : ItemStack.FromBlock(mIsRed ? BlockType.RedMushroom : BlockType.BrownMushroom, n);
    }
}