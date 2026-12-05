using Newtonsoft.Json.Linq;


namespace DCI.Terrain;

/// <summary>A block placement relative to a Structure's local origin (0,0,0).</summary>
public struct StructureBlock
{
    public int X, Y, Z;
    public BlockType Block;
    public byte Metadata;
}

/// <summary>A prefab in memory: its box size and block placements, loaded from or exported to JSON.</summary>
public class Structure
{
    public string Name;
    public int SizeX, SizeY, SizeZ;
    public List<StructureBlock> Blocks = new();
}

/// <summary>Loads and caches structure JSON, stamps structures and exports selections; StructureScatterer picks sites.</summary>
public class StructureLoader
{
    private const string STRUCTURES_PATH = "Resources/Structures/";

    private readonly Dictionary<string, Structure> mCache = new();

    private Random mStructureRandom = new Random();

    public void SeedRandom(int seed)
    {
        mStructureRandom = new Random(seed);
    }

    public Structure Load(string fileName)
    {
        if (mCache.TryGetValue(fileName, out var cached))
            return cached;

        string path = Path.Combine(STRUCTURES_PATH, fileName);
        var json = JObject.Parse(File.ReadAllText(path));

        var size = json["size"]!;
        var structure = new Structure()
        {
            Name = json["name"]!.ToString(),
            SizeX = size["x"]!.Value<int>(),
            SizeY = size["y"]!.Value<int>(),
            SizeZ = size["z"]!.Value<int>()
        };

        foreach (JArray arr in json["blocks"]!)
        {
            string type = arr[3].Value<string>()!;

            // "Void": this cell isn't part of the structure; whatever terrain is there stays
            if (type == "Void")
                continue;

            structure.Blocks.Add(new StructureBlock()
            {
                X = arr[0].Value<int>(),
                Y = arr[1].Value<int>(),
                Z = arr[2].Value<int>(),
                Block = Enum.Parse<BlockType>(type),
                // Optional fifth element, so older prefabs load unchanged
                Metadata = arr.Count > 4 ? arr[4].Value<byte>() : (byte)0,
            });
        }

        mCache[fileName] = structure;
        return structure;
    }

    public void Place(World world, Structure structure, int originX, int originY, int originZ,
        bool changeRandomBlocks = false, BlockType rndOriginalType = BlockType.Air,
        BlockType rndNewType = BlockType.Air, float rndChance = 0.0f)
    {
        foreach (var block in structure.Blocks)
        {
            var blockToPlace = block.Block;
            if (changeRandomBlocks)
            {
                if (block.Block == rndOriginalType)
                {
                    if (mStructureRandom.NextDouble() < rndChance)
                    {
                        blockToPlace = rndNewType;
                    }
                }
            }

            int wx = originX + block.X, wy = originY + block.Y, wz = originZ + block.Z;

            world.SetBlock(wx, wy, wz, blockToPlace);

            // Structures aren't reproducible from the seed, so only chunks actually touched must be saved
            world.SetChunkAsModified(wx, wy, wz);
        }
    }

    /// <summary>Exports the region between two corners to a new numbered JSON file (the F1 and F2 selection).</summary>
    public static string Export(World world, Vector3i corner1, Vector3i corner2)
    {
        int minX = Math.Min(corner1.X, corner2.X);
        int minY = Math.Min(corner1.Y, corner2.Y);
        int minZ = Math.Min(corner1.Z, corner2.Z);
        int maxX = Math.Max(corner1.X, corner2.X);
        int maxY = Math.Max(corner1.Y, corner2.Y);
        int maxZ = Math.Max(corner1.Z, corner2.Z);

        var blocks = new JArray();
        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    var block = world.GetBlock(x, y, z);
                    int meta = world.GetMetadata(x, y, z);
                    var entry = new JArray(x - minX, y - minY, z - minZ, block.ToString());
                    if (meta != 0)
                    {
                        entry.Add(meta);
                    }
                    blocks.Add(entry);
                }
            }
        }

        var json = new JObject()
        {
            ["name"] = "",
            ["size"] = new JObject()
            {
                ["x"] = maxX - minX + 1,
                ["y"] = maxY - minY + 1,
                ["z"] = maxZ - minZ + 1
            },
            ["blocks"] = blocks
        };

        Directory.CreateDirectory(STRUCTURES_PATH);

        int number = 1;
        while (File.Exists(Path.Combine(STRUCTURES_PATH, $"structure_{number:D3}.json")))
        {
            number++;
        }

        string fileName = $"structure_{number:D3}.json";
        string fullPath = Path.GetFullPath(Path.Combine(STRUCTURES_PATH, fileName));
        File.WriteAllText(fullPath, json.ToString());
        Console.WriteLine($"Exported structure to: {fullPath}");
        return fullPath;
    }
}