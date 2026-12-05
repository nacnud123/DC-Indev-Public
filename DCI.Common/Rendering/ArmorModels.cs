using DCI.Core;
using DCI.Items;

namespace DCI.Rendering;

public static class ArmorModels
{
    public enum Piece
    {
        Helmet,
        Chestplate,
        Sleeve,
        Waist,
        Leggings,
        Boots
    }

    private static readonly Dictionary<(ArmorTier, Piece), IRenderHandle?> sModels = new();

    public static void Clear() => sModels.Clear();

    public static IRenderHandle? Get(ArmorTier tier, Piece piece)
    {
        if (sModels.TryGetValue((tier, piece), out var model))
            return model;

        string texture = $"Resources/Entities/Armor/{tier}/{piece}.png";
        model = Assets.Exists(texture) ? RenderBackend.Current.LoadModel(MeshFor(piece), texture) : null;

        sModels[(tier, piece)] = model;

        return model;
    }

    private static string MeshFor(Piece piece) => piece switch
    {
        Piece.Helmet => PlayerModel.HEAD_MODEL,
        Piece.Chestplate or Piece.Waist => PlayerModel.BODY_MODEL,
        Piece.Sleeve => PlayerModel.ARM_MODEL,
        _ => PlayerModel.LEG_MODEL
    };
    
    public static float InflatePixels(Piece piece) => piece is Piece.Waist or Piece.Leggings ? 0.5f : 1f;
}