using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.Rendering;

/// <summary>Top block and average colour sampling for the map item, using the render backend's atlas pixels.</summary>
public static class BlockColorSampler
{
    public static int FindTopBlock(World world, int worldX, int worldZ, int worldHeight)
    {
        for (int y = worldHeight - 1; y >= 0; y--)
        {
            if (world.GetBlock(worldX, y, worldZ) != BlockType.Air)
                return y;
        }
        return -1;
    }

    public static (byte r, byte g, byte b) SampleTopColor(World world, int x, int y, int z)
    {
        var block = world.GetBlock(x, y, z);
        byte meta = (byte)world.GetMetadata(x, y, z);
        var (r, g, b) = SampleTile(Get(block).GetTopTexture(meta));
        var tint = TopTint(world, x, z, block, meta);
        return ((byte)(r * tint.X), (byte)(g * tint.Y), (byte)(b * tint.Z));
    }

    private static readonly Vector3 DefaultGrassTint = new(0.49f, 0.74f, 0.33f);
    private static readonly Vector3 DefaultFoliageTint = new(0.36f, 0.68f, 0.19f);

    private static Vector3 TopTint(World world, int x, int z, BlockType block, byte meta) => block switch
    {
        BlockType.Wool => WoolColorTable.Get(meta),
        BlockType.Grass => ColumnTint(world, x, z, foliage: false) ?? DefaultGrassTint,
        BlockType.GrassTuft => TuftTint(world, x, z) ?? ColumnTint(world, x, z, foliage: false) ?? DefaultGrassTint,
        BlockType.Leaves => ColumnTint(world, x, z, foliage: true) ?? DefaultFoliageTint,
        _ => Vector3.One,
    };

    private static Vector3? ColumnTint(World world, int x, int z, bool foliage)
    {
        var chunk = world.GetChunk(x >> 4, z >> 4);
        if (chunk == null)
            return null;

        var tint = (foliage ? chunk.FoliageTint : chunk.GrassTint)[(x & 15) + (z & 15) * Chunk.WIDTH];
        return tint == Vector3.Zero ? null : tint;
    }

    private static Vector3? TuftTint(World world, int x, int z)
    {
        var tint = world.GetChunk(x >> 4, z >> 4)?.TuftTint[(x & 15) + (z & 15) * Chunk.WIDTH];
        return tint == Vector3.Zero ? null : tint;
    }

    private static Block Get(BlockType type) => BlockRegistry.Get(type);

    public static (byte r, byte g, byte b) SampleTopColor(BlockType blockType) => SampleTile(BlockRegistry.GetTopTexture(blockType));

    private static (byte r, byte g, byte b) SampleTile(TextureCoords coords)
    {
        var atlas = RenderBackend.Current.GetAtlasRgba(itemAtlas: false);
        if (atlas == null)
            return (128, 128, 128);

        var (rgba, tilePixels, atlasTiles) = atlas.Value;
        int atlasPixels = tilePixels * atlasTiles;

        int tileCol = Math.Clamp((int)(coords.TopLeft.X * atlasTiles), 0, atlasTiles - 1);
        int tileRow = Math.Clamp((int)(coords.TopLeft.Y * atlasTiles), 0, atlasTiles - 1);

        int startX = tileCol * tilePixels;
        int startY = tileRow * tilePixels;

        long sumR = 0, sumG = 0, sumB = 0, count = 0;
        for (int py = startY; py < startY + tilePixels; py++)
        {
            for (int px = startX; px < startX + tilePixels; px++)
            {
                int idx = (py * atlasPixels + px) * 4;
                if (rgba[idx + 3] == 0)
                    continue;
                sumR += rgba[idx + 0];
                sumG += rgba[idx + 1];
                sumB += rgba[idx + 2];
                count++;
            }
        }

        if (count == 0)
            return (128, 128, 128);

        return ((byte)(sumR / count), (byte)(sumG / count), (byte)(sumB / count));
    }
}
