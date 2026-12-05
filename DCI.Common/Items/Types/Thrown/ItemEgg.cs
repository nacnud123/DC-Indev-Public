using DCI.Net;
using DCI.Core;
using DCI.GameEntity;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Utils;

namespace DCI.Items;

public class ItemEgg : Item
{
    public override ItemType Type => ItemType.Egg;
    public override string Name => "Egg";
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(4, 6);
    public override int MaxStackSize => 16;
    public override bool SkipBlockRaycast => true;

    public override bool OnUse(World world, Vector3i blockPos, Vector3i? placePos)
    {
        var player = GameContext.Current.GetPlayer;
        if (player == null)
            return false;

        world.AddEntity(new EggEntity(player));
        var eye = player.Camera.Position;
        GameContext.Current.PlayEffect(EffectId.Throw,
            new Vector3i((int)MathF.Floor(eye.X), (int)MathF.Floor(eye.Y), (int)MathF.Floor(eye.Z)), 0);
        return true;
    }
}
