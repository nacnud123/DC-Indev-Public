using System.IO.Compression;

namespace DCI.Saving;

public class MapData
{
    public const int SIZE = 128;
    public byte[] Pixels = new byte[SIZE * SIZE * 3];
    public int CenterX, CenterZ;
    public byte Dimension;

    [NonSerialized] public bool IsDirty;
}

public static class MapRegistry
{
    private static readonly Dictionary<int, MapData> sMaps = new();
    private static int sNextId = 1;

    public static int CreateNew(int centerX, int centerZ, int dimension)
    {
        int id = sNextId++;
        sMaps[id] = new MapData() { CenterX = centerX, CenterZ = centerZ, Dimension = (byte)dimension };
        return id;
    }

    public static MapData Get(int id) => sMaps[id];

    public static void Clear()
    {
        sMaps.Clear();
        sNextId = 1;
    }

    private static string MapsDir(string worldFolder) => Path.Combine(worldFolder, "maps");
    private static string MapFile(string worldFolder, int id) => Path.Combine(MapsDir(worldFolder), $"map_{id}.dat");

    public static void Save(string worldFolder, int id)
    {
        var map = sMaps[id];
        Directory.CreateDirectory(MapsDir(worldFolder));

        using var file = new FileStream(MapFile(worldFolder, id), FileMode.Create);
        using var gzip = new GZipStream(file, CompressionLevel.Fastest);
        using var w = new BinaryWriter(gzip);

        w.Write(map.CenterX);
        w.Write(map.CenterZ);
        w.Write(map.Pixels);
        w.Write(map.Dimension);
    }

    public static MapData Load(string worldFolder, int id)
    {
        using var file = new FileStream(MapFile(worldFolder, id), FileMode.Open);
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var r = new BinaryReader(gzip);

        var map = new MapData()
        {
            CenterX = r.ReadInt32(),
            CenterZ = r.ReadInt32(),
        };
        map.Pixels = r.ReadBytes(MapData.SIZE * MapData.SIZE * 3);
        int dimension = r.BaseStream.ReadByte();
        map.Dimension = (byte)Math.Max(dimension, 0);
        map.IsDirty = true;
        sMaps[id] = map;
        return map;
    }

    public static void SaveAll(string worldFolder)
    {
        foreach (var id in sMaps.Keys)
        {
            Save(worldFolder, id);
        }
    }

    public static void LoadAll(string worldFolder)
    {
        Clear();
        string dir = MapsDir(worldFolder);
        if (!Directory.Exists(dir))
            return;

        foreach (var path in Directory.GetFiles(dir, "map_*.dat"))
        {
            string name = Path.GetFileNameWithoutExtension(path);
            if (int.TryParse(name.AsSpan("map_".Length), out int id))
            {
                Load(worldFolder, id);
                sNextId = Math.Max(sNextId, id + 1);
            }
        }
    }
}
