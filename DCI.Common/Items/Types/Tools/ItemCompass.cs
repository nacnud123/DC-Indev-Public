using DCI.Core;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Utils;

namespace DCI.Items;

public class ItemCompass : Item
{
    public override ItemType Type => ItemType.Compass;
    public override string Name => "Compass";
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(12, 1);
    public override int MaxStackSize => 64;

    private const int TILE_X = 12, TILE_Y = 1;
    private const int SIZE = 16;

    private byte[]? mBackground;
    private AngleSpring mSpring;

    public void Reset() => mBackground = null;

    public void Tick()
    {
        mBackground ??= AtlasTileSampler.CopyTile(itemAtlas: true, TILE_X, TILE_Y);

        var player = GameContext.Current!.GetPlayer;
        var toSpawn = GameContext.Current.GetWorld.WorldSpawn - player.Position;

        float playerYaw = MathF.Atan2(player.Camera.Front.X, player.Camera.Front.Z);
        double target = Math.Atan2(toSpawn.X, toSpawn.Z) - playerYaw;
        if (GameContext.Current.GetWorld.IsNether)
            target = Random.Shared.NextDouble() * Math.PI * 2.0;
        mSpring.Step(target);

        float angle = (float)mSpring.Angle;
        var pixels = mBackground != null ? (byte[])mBackground.Clone() : new byte[SIZE * SIZE * 4];

        // Needle lengths are for a 16 pixel tile; a high resolution pack's tile scales them
        int size = (int)MathF.Sqrt(pixels.Length / 4);
        float scale = size / (float)SIZE;
        NeedleIcon.DrawOnto(pixels, size, size,
        [
            (angle, 2.4f * scale, (128, 128, 128)),
            (angle, 4.8f * scale, (200, 40, 40)),
            (angle + MathF.PI, 2.4f * scale, (128, 128, 128))
        ]);

        RenderBackend.Current.UpdateAtlasRegion(itemAtlas: true, TILE_X, TILE_Y, pixels);
    }
}
