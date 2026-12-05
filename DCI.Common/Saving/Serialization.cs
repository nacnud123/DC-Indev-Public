using System.IO.Compression;
using System.Xml.Serialization;
using DCI.Core;
using DCI.Terrain;

namespace DCI.Saving;

/// <summary>An (X, Y, Z, BlockType) tuple passed around save and load code; never written to disk itself.</summary>
public struct SaveBlock
{
    public int X, Y, Z;
    public BlockType Block;
}

/// <summary>Saving and loading under DCIndevSaves/&lt;WorldName&gt;/: chunk files and world XML.</summary>
public class Serialization
{
    public static string WorldName { get; set; } = "Testing";

    public const string SAVE_LOCATION = "DCIndevSaves";

    public static string SaveLocation() => SaveLocation(WorldName);

    private static string SaveLocation(string worldName)
    {
        string saveLocation = SAVE_LOCATION + "/" + worldName + "/";

        if (!Directory.Exists(saveLocation))
        {
            Directory.CreateDirectory(saveLocation);
        }

        return saveLocation;
    }

    public static bool RenameWorld(string oldName, string newName)
    {
        newName = newName.Trim();
        if (newName.Length == 0 || newName == oldName || newName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return false;

        string target = SAVE_LOCATION + "/" + newName;
        if (Directory.Exists(target))
            return false;

        Directory.Move(SAVE_LOCATION + "/" + oldName, target);
        if (LoadWorldData(newName) is { } data)
        {
            data.WorldName = newName;
            SaveWorldMetadata(newName, data);
        }

        return true;
    }

    /// <summary>
    /// A folder safe name for a new world that no existing world uses: invalid characters become '_',
    /// and a taken name gets " (2)", " (3)" and so on, so creating a world never writes into another's folder.
    /// </summary>
    public static string UniqueWorldName(string name)
    {
        name = name.Trim();
        foreach (char c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }
        // Windows rejects these characters too, and the save folder may be copied there
        foreach (char c in "<>:\"/\\|?*")
        {
            name = name.Replace(c, '_');
        }
        name = name.TrimEnd('.', ' ');
        if (name.Length == 0)
            name = "New World";

        // Case insensitive, since two names differing only in case are one folder on Windows
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (Directory.Exists(SAVE_LOCATION))
        {
            foreach (var dir in Directory.GetDirectories(SAVE_LOCATION))
            {
                taken.Add(Path.GetFileName(dir));
            }
        }

        string candidate = name;
        for (int n = 2; taken.Contains(candidate); n++)
        {
            candidate = $"{name} ({n})";
        }
        return candidate;
    }

    public static string FileName(int x, int z) => $"chunk_{x}_{z}.bin";
    public static string GetWorldDataFile() => "world_info.xml";

    private const string ENTITY_FILE = "entities.xml";

    public static SavedEntityFile? LoadEntityFile(string dir)
    {
        string path = Path.Combine(dir, ENTITY_FILE);
        if (!File.Exists(path))
            return null;

        var serializer = new XmlSerializer(typeof(SavedEntityFile));
        using var stream = new FileStream(path, FileMode.Open);
        return (SavedEntityFile?)serializer.Deserialize(stream);
    }

    /// <summary>Written to a temporary file and renamed into place, so a crash mid-write keeps the old file.</summary>
    public static void SaveEntityFile(string dir, SavedEntityFile file)
    {
        string path = Path.Combine(dir, ENTITY_FILE);
        string tmp = path + ".tmp";

        var serializer = new XmlSerializer(typeof(SavedEntityFile));
        using (var stream = new FileStream(tmp, FileMode.Create))
        {
            serializer.Serialize(stream, file);
        }

        File.Move(tmp, path, overwrite: true);
    }

    public static WorldSaveData? LoadWorldData(string worldName)
    {
        string metaDataFilePath = Path.Combine(SaveLocation(worldName), GetWorldDataFile());

        if (!File.Exists(metaDataFilePath))
        {
            return null;
        }

        var serializer = new XmlSerializer(typeof(WorldSaveData));
        using (var stream = new FileStream(metaDataFilePath, FileMode.Open))
        {
            return (WorldSaveData)serializer.Deserialize(stream);
        }
    }

    public static void SaveWorldMetadata(WorldSaveData saveData) =>
        SaveWorldMetadata(WorldName, saveData);

    private static void SaveWorldMetadata(string worldName, WorldSaveData saveData)
    {
        string metadataPath = Path.Combine(SaveLocation(worldName), GetWorldDataFile());

        var serializer = new XmlSerializer(typeof(WorldSaveData));
        using var stream = new FileStream(metadataPath, FileMode.Create);
        serializer.Serialize(stream, saveData);
    }

    public static void UpdateLastPlayed(string worldName)
    {
        var worldData = LoadWorldData(worldName);
        if (worldData != null)
        {
            worldData.LastPlayed = DateTime.Now;
            SaveWorldMetadata(worldName, worldData);
        }
    }

    public static WorldSaveData CreateWorld(string worldName, int? customSeed = null, float worldTime = .1f, bool isCreative = false,
        Core.Difficulty difficulty = Core.Difficulty.Normal)
    {
        WorldSaveData worldData = new WorldSaveData()
        {
            ID = GenerateWorldId(),
            WorldName = worldName,
            Seed = customSeed ?? GenSeed(worldName),
            LastPlayed = DateTime.Now,
            WorldTime = worldTime,
            IsCreative = isCreative,
            Difficulty = (int)difficulty,
        };

        SaveWorldMetadata(worldData);
        return worldData;
    }

    private static int GenerateWorldId()
    {
        return Math.Abs(Guid.NewGuid().GetHashCode());
    }

    /// <summary>The Create World seed field: blank is random (null), a number is used as is, other text is hashed.</summary>
    public static int? ParseSeed(string text)
    {
        text = text.Trim();
        if (text.Length == 0)
            return null;

        if (int.TryParse(text, out int seed))
            return seed;

        // Bigger numbers fold their halves together, since world seeds are ints
        if (long.TryParse(text, out long number))
            return (int)(number ^ (number >>> 32));

        // Java's String.hashCode, stable across runs (string.GetHashCode isn't)
        int hash = 0;
        foreach (char c in text)
        {
            hash = unchecked(31 * hash + c);
        }
        return hash;
    }

    private static int GenSeed(string worldName)
    {
        int hash = worldName.GetHashCode();

        var today = DateTime.Today;
        int dateHash = today.GetHashCode();

        int seed = Math.Abs(hash ^ dateHash);
        return seed;
    }

    public static void SaveChunk(Chunk chunk) => SaveChunk(chunk, SaveLocation());

    public static void SaveChunk(Chunk chunk, string saveDir)
    {
        Directory.CreateDirectory(saveDir);
        string saveFile = Path.Combine(saveDir, FileName(chunk.ChunkX, chunk.ChunkZ));
        // Write to a temp file and rename once flushed, so a crash mid write leaves the old save intact
        string tempFile = saveFile + ".tmp";

        using (var fileStream = new FileStream(tempFile, FileMode.Create))
        // Optimal is still well under a millisecond a chunk on the dense format, for files about a quarter smaller than Fastest
        using (var gzipStream = new GZipStream(fileStream, CompressionLevel.Optimal))
        using (var writer = new BinaryWriter(gzipStream))
        {
            writer.Write(chunk.ChunkX);
            writer.Write(chunk.ChunkZ);

            ChunkBlob.Write(writer, chunk);
        }

        File.Move(tempFile, saveFile, true);
    }

    public static bool Load(Chunk chunk)
    {
        string saveFile = Path.Combine(SaveLocation(), FileName(chunk.ChunkX, chunk.ChunkZ));

        if (!File.Exists(saveFile))
            return false;

        using var fileStream = new FileStream(saveFile, FileMode.Open);
        using var gzipStream = new GZipStream(fileStream, CompressionMode.Decompress);
        using var reader = new BinaryReader(gzipStream);

        reader.ReadInt32(); // chunk X, already known from the filename
        reader.ReadInt32(); // chunk Z

        ChunkBlob.Read(reader, chunk);

        Console.WriteLine($"Loaded chunk at {chunk.ChunkX}, {chunk.ChunkZ} from {SaveLocation()}");
        return true;
    }
    
    public static bool HasSavedChunks(string worldName)
    {
        string worldPath = Path.Combine(SAVE_LOCATION, worldName);
        if (!Directory.Exists(worldPath))
            return false;
        return Directory.GetFiles(worldPath, "chunk_*.bin").Length > 0;
    }

    public static void DeleteWorld(string worldName)
    {
        string worldPath = Path.Combine(SAVE_LOCATION, worldName);
        if (Directory.Exists(worldPath))
        {
            Directory.Delete(worldPath, true);
            Console.WriteLine($"Deleted world: {worldName}");
        }
    }

    public static List<WorldSaveData> GetAllWorlds()
    {
        var worlds = new List<WorldSaveData>();
            
        if (!Directory.Exists(SAVE_LOCATION))
            return worlds;

        var worldDirs = Directory.GetDirectories(SAVE_LOCATION);
            
        foreach (var dir in worldDirs)
        {
            string worldName = Path.GetFileName(dir);
            var worldData = LoadWorldData(worldName);
            if (worldData != null)
            {
                var data = worldData;

                if (data.LastPlayed == DateTime.MinValue)
                {
                    try
                    {
                        data.LastPlayed = Directory.GetCreationTime(dir);
                    }
                    catch
                    {
                        data.LastPlayed = DateTime.Now.AddDays(-365);
                    }
                }

                worlds.Add(data);
            }
        }

        worlds.Sort((w1, w2) => w2.LastPlayed.CompareTo(w1.LastPlayed));

        return worlds;
    }

    public static string NetherSaveLocation()
    {
        string dir = SaveLocation() + "Nether";
        Directory.CreateDirectory(dir);
        return dir;
    }
}
