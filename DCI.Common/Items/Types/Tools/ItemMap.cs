using DCI.Rendering;
using DCI.Saving;
using DCI.Terrain;
using DCI.Utils;

namespace DCI.Items;

public class ItemMap : Item
{
    public override ItemType Type => ItemType.Map;
    public override string Name => "Map";
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(14, 1);
    public override int MaxStackSize => 1;

    private IRenderHandle? mTexture;
    private IRenderHandle? mBackground;
    private IRenderHandle? mIcons;

    private const int COLUMNS_PER_TICK = 64;
    private const int EXPLORE_RADIUS = 32;
    private const int MARKER_TURNS = 16;
    private int mScanCursor;

    public IRenderHandle? GetBackground() =>
        mBackground ??= RenderBackend.Current.LoadTexture("Resources/Misc/mapbg.png");

    /// <summary>Scans a window around the player's current position each tick, so nearby pixels fill in first</summary>
    public void TickWhileHeld(ItemStack stack, World world, Vector3 playerPos)
    {
        if (stack.ExtraData == 0)
            return; // Game.cs assigns a real id the first tick a fresh map is held, before this runs

        var map = MapRegistry.Get(stack.ExtraData);

        if (map.Dimension != DimensionOf(world))
            return;

        int centerPx = (int)playerPos.X - map.CenterX + MapData.SIZE / 2;
        int centerPz = (int)playerPos.Z - map.CenterZ + MapData.SIZE / 2;

        int minPx = Math.Max(0, centerPx - EXPLORE_RADIUS),
            maxPx = Math.Min(MapData.SIZE - 1, centerPx + EXPLORE_RADIUS);
        int minPz = Math.Max(0, centerPz - EXPLORE_RADIUS),
            maxPz = Math.Min(MapData.SIZE - 1, centerPz + EXPLORE_RADIUS);
        int windowW = maxPx - minPx + 1, windowH = maxPz - minPz + 1;
        if (windowW <= 0 || windowH <= 0)
            return;

        int windowSize = windowW * windowH;
        for (int i = 0; i < COLUMNS_PER_TICK && i < windowSize; i++)
        {
            int local = (mScanCursor + i) % windowSize;
            int px = minPx + local % windowW;
            int pz = minPz + local / windowW;
            int worldX = map.CenterX - MapData.SIZE / 2 + px;
            int worldZ = map.CenterZ - MapData.SIZE / 2 + pz;

            if (Vector2.Distance(new Vector2(worldX, worldZ), new Vector2(playerPos.X, playerPos.Z)) > EXPLORE_RADIUS)
                continue;

            int topY = BlockColorSampler.FindTopBlock(world, worldX, worldZ, Chunk.HEIGHT);
            if (topY < 0)
                continue;

            var (r, g, b) = BlockColorSampler.SampleTopColor(world, worldX, topY, worldZ);

            int neighborY = BlockColorSampler.FindTopBlock(world, worldX + 1, worldZ, Chunk.HEIGHT);
            float shade = neighborY > topY ? .85f : neighborY < topY ? 1.15f : 1.0f;

            int idx = pz * MapData.SIZE + px;
            int o = idx * 3;
            map.Pixels[o] = (byte)Math.Clamp(r * shade, 0, 255);
            map.Pixels[o + 1] = (byte)Math.Clamp(g * shade, 0, 255);
            map.Pixels[o + 2] = (byte)Math.Clamp(b * shade, 0, 255);
            map.IsDirty = true;
        }

        mScanCursor = (mScanCursor + COLUMNS_PER_TICK) % windowSize;
    }

    public static int DimensionOf(World world) => world.IsNether ? 1 : 0;

    public IRenderHandle? GetIcons() => mIcons ??= RenderBackend.Current.LoadTexture("Resources/Misc/mapicons.png");

    public static (float U, float V, float Angle)? PlayerMarker(MapData map, int dimension, Vector3 position,
        Vector3 facing, int tick)
    {
        const float HALF = MapData.SIZE / 2f;
        float px = position.X - map.CenterX, pz = position.Z - map.CenterZ;
        if (map.Dimension != dimension || px < -HALF || pz < -HALF || px > HALF || pz > HALF)
            return null;

        int turn;
        if (dimension == 1)
        {
            int t = tick / 10;
            turn = (int)(((uint)t * 2654435761u) >> 28);
        }
        else
        {
            turn = (int)MathF.Round(MathF.Atan2(-facing.X, facing.Z) / (MathF.Tau / MARKER_TURNS));
        }

        float u = MathF.Round((px + HALF) * 2f) / 2f / MapData.SIZE;
        float v = MathF.Round((pz + HALF) * 2f) / 2f / MapData.SIZE;
        return (u, v, turn * MathF.Tau / MARKER_TURNS);
    }

    public IRenderHandle? GetTexture(ItemStack stack)
    {
        if (stack.ExtraData == 0)
            return null;

        mTexture ??= RenderBackend.Current.CreateDynamicTexture(MapData.SIZE, MapData.SIZE);
        var map = MapRegistry.Get(stack.ExtraData);
        if (map.IsDirty)
        {
            RenderBackend.Current.UpdateDynamicTexture(mTexture, ToRgba(map.Pixels));
            map.IsDirty = false;
        }

        return mTexture;
    }

    private static byte[] ToRgba(byte[] rgb)
    {
        var rgba = new byte[rgb.Length / 3 * 4];
        for (int i = 0, o = 0; i < rgb.Length; i += 3, o += 4)
        {
            rgba[o] = rgb[i];
            rgba[o + 1] = rgb[i + 1];
            rgba[o + 2] = rgb[i + 2];
            rgba[o + 3] = 255;
        }

        return rgba;
    }
}