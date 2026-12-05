namespace DCI.Terrain;

public enum TreeShape
{
    Oak,
    Spruce,
    Birch,
}

public static class TreeShapeNames
{
    public static string Of(byte metadata) => ((TreeShape)metadata).ToString();
}

public readonly struct BiomeDefinition
{
    public string Name { get; init; }
    public BlockType SurfaceBlock { get; init; }
    public BlockType FillerBlock { get; init; }
    public int TreesPerChunk { get; init; }
    public TreeShape TreeShape { get; init; }
    public int TallGrassPerChunk { get; init; }
    public Vector3 GrassTint { get; init; }
    public Vector3 FoliageTint { get; init; }
    public bool IsCold { get; init; }
    public bool IsDry { get; init; }
    public TreeShape? AltTree { get; init; }
    public int AltTreeOneIn { get; init; }
    
    public TreeShape PickTree(Random rng) =>
        AltTree is { } alt && AltTreeOneIn > 0 && rng.Next(AltTreeOneIn) == 0 ? alt : TreeShape;
}

public class BiomeRegistry
{
    public static BiomeDefinition Get(BiomeType type) => type switch
    {
        BiomeType.Desert => new()
        {
            SurfaceBlock = BlockType.Sand, FillerBlock = BlockType.Sand, TreesPerChunk = 0,
            TallGrassPerChunk = 0, IsDry = true,
            GrassTint = new Vector3(0.694f, 0.725f, 0.329f), FoliageTint = new Vector3(0.620f, 0.655f, 0.161f)
        },
        BiomeType.Rainforest => new()
        {
            SurfaceBlock = BlockType.Grass, FillerBlock = BlockType.Dirt, TreesPerChunk = 12,
            TreeShape = TreeShape.Oak, TallGrassPerChunk = 10,
            GrassTint = new Vector3(0.302f, 0.800f, 0.212f), FoliageTint = new Vector3(0.133f, 0.745f, 0.016f)
        },
        BiomeType.Tundra => new()
        {
            SurfaceBlock = BlockType.Grass, FillerBlock = BlockType.Dirt, TreesPerChunk = 0,
            IsCold = true,
            GrassTint = new Vector3(0.514f, 0.710f, 0.576f), FoliageTint = new Vector3(0.388f, 0.635f, 0.471f)
        },
        BiomeType.Taiga => new()
        {
            SurfaceBlock = BlockType.Grass, FillerBlock = BlockType.Dirt, TreesPerChunk = 8,
            TreeShape = TreeShape.Spruce, IsCold = true, TallGrassPerChunk = 4,
            GrassTint = new Vector3(0.525f, 0.722f, 0.498f), FoliageTint = new Vector3(0.408f, 0.647f, 0.373f),
        },
        BiomeType.Swampland => new()
        {
            SurfaceBlock = BlockType.Grass, FillerBlock = BlockType.Dirt, TreesPerChunk = 3,
            TallGrassPerChunk = 12,
            GrassTint = new Vector3(0.478f, 0.745f, 0.388f), FoliageTint = new Vector3(0.349f, 0.678f, 0.235f)
        },
        BiomeType.SeasonalForest => new()
        {
            SurfaceBlock = BlockType.Grass, FillerBlock = BlockType.Dirt, TreesPerChunk = 6,
            TreeShape = TreeShape.Oak, TallGrassPerChunk = 4,
            GrassTint = new Vector3(0.463f, 0.769f, 0.259f), FoliageTint = new Vector3(0.333f, 0.710f, 0.075f)
        },
        BiomeType.Forest => new()
        {
            SurfaceBlock = BlockType.Grass, FillerBlock = BlockType.Dirt, TreesPerChunk = 8,
            TreeShape = TreeShape.Oak, TallGrassPerChunk = 5,
            GrassTint = new Vector3(0.541f, 0.749f, 0.341f), FoliageTint = new Vector3(0.427f, 0.678f, 0.173f),
            AltTree = TreeShape.Birch, AltTreeOneIn = 5,
        },
        BiomeType.Savanna => new()
        {
            SurfaceBlock = BlockType.Grass, FillerBlock = BlockType.Dirt, TreesPerChunk = 2,
            TreeShape = TreeShape.Oak, TallGrassPerChunk = 8,
            GrassTint = new Vector3(0.600f, 0.729f, 0.392f), FoliageTint = new Vector3(0.502f, 0.659f, 0.235f)
        },
        BiomeType.Shrubland => new()
        {
            SurfaceBlock = BlockType.Grass, FillerBlock = BlockType.Dirt, TreesPerChunk = 1,
            TreeShape = TreeShape.Oak, TallGrassPerChunk = 6,
            GrassTint = new Vector3(0.600f, 0.733f, 0.357f), FoliageTint = new Vector3(0.498f, 0.663f, 0.196f)
        },
        BiomeType.Plains => new()
        {
            SurfaceBlock = BlockType.Grass, FillerBlock = BlockType.Dirt, TreesPerChunk = 1,
            TreeShape = TreeShape.Oak, TallGrassPerChunk = 10,
            GrassTint = new Vector3(0.600f, 0.745f, 0.302f), FoliageTint = new Vector3(0.506f, 0.675f, 0.125f)
        },
        BiomeType.IceDesert => new()
        {
            SurfaceBlock = BlockType.Sand, FillerBlock = BlockType.Sand, TreesPerChunk = 0,
            TallGrassPerChunk = 0, IsCold = true, IsDry = true,
            GrassTint = new Vector3(0.75f, 0.80f, 0.72f), FoliageTint = new Vector3(0.75f, 0.80f, 0.72f)
        },
    };
}