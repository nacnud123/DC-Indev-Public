using System.IO.Compression;

using DCI.Terrain;

namespace DCI.Saving;

/// <summary>Chunk format: [int32 DENSE_MARKER][byte version], then every cell's type, then every cell's metadata, both in y/z/x order.
/// Older saves start with [int32 count] instead, then per non air block [uint16 index][type, high bit if metadata][metadata]; both still read.</summary>
public static class ChunkBlob
{
    private const int DENSE_MARKER = -1;
    private const byte DENSE_VERSION = 1;
    private const int CELLS = Chunk.WIDTH * Chunk.DEPTH * Chunk.HEIGHT;

    /// <summary>Whole arrays compress around 20 times smaller than the old per block list, whose ever changing positions hardly compress at all</summary>
    public static void Write(BinaryWriter w, Chunk chunk)
    {
        var types = new byte[CELLS];
        var metas = new byte[CELLS];

        // y/z/x, the same order as the old format's packed index
        int i = 0;
        for (int y = 0; y < Chunk.HEIGHT; y++)
        {
            for (int z = 0; z < Chunk.DEPTH; z++)
            {
                for (int x = 0; x < Chunk.WIDTH; x++, i++)
                {
                    types[i] = (byte)chunk.GetBlock(x, y, z);
                    metas[i] = (byte)chunk.GetMetadata(x, y, z);
                }
            }
        }

        w.Write(DENSE_MARKER);
        w.Write(DENSE_VERSION);
        w.Write(types);
        w.Write(metas);
    }

    /// <summary>Reads with the chunk's thread safe raw setters, so it can run on a worker thread; true if it was the old format</summary>
    public static bool Read(BinaryReader r, Chunk chunk)
    {
        int first = r.ReadInt32();
        if (first == DENSE_MARKER)
        {
            ReadDense(r, chunk);
            return false;
        }

        ReadSparse(r, chunk, first);
        return true;
    }

    private static void ReadDense(BinaryReader r, Chunk chunk)
    {
        byte version = r.ReadByte();
        if (version != DENSE_VERSION)
            throw new InvalidDataException($"Unknown chunk format version {version}");

        byte[] types = r.ReadBytes(CELLS);
        byte[] metas = r.ReadBytes(CELLS);
        if (types.Length != CELLS || metas.Length != CELLS)
            throw new EndOfStreamException("Chunk data is cut short");

        int i = 0;
        for (int y = 0; y < Chunk.HEIGHT; y++)
        {
            for (int z = 0; z < Chunk.DEPTH; z++)
            {
                for (int x = 0; x < Chunk.WIDTH; x++, i++)
                {
                    // A new chunk is all air already
                    if (types[i] != (byte)BlockType.Air)
                    {
                        chunk.SetBlockGenerating(x, y, z, (BlockType)types[i]);
                    }
                    if (metas[i] != 0)
                    {
                        chunk.SetMetadataGenerating(x, y, z, metas[i]);
                    }
                }
            }
        }
    }

    /// <summary>The old per block list, kept so existing saves load</summary>
    private static void ReadSparse(BinaryReader r, Chunk chunk, int count)
    {
        for (int i = 0; i < count; i++)
        {
            ushort packed = r.ReadUInt16();
            byte raw = r.ReadByte();
            bool hasMeta = (raw & 0x80) != 0;
            byte type = (byte)(raw & 0x7F);
            byte meta = hasMeta ? r.ReadByte() : (byte)0;

            // Inverse of the packing in Write
            int x = packed % Chunk.WIDTH;
            int z = (packed / Chunk.WIDTH) % Chunk.DEPTH;
            int y = packed / (Chunk.WIDTH * Chunk.DEPTH);

            chunk.SetBlockGenerating(x, y, z, (BlockType)type);
            if (meta != 0)
            {
                chunk.SetMetadataGenerating(x, y, z, meta);
            }
        }
    }

    public static bool TryLoadFromDisk(Chunk chunk, string saveDir)
    {
        string path = Path.Combine(saveDir, Serialization.FileName(chunk.ChunkX, chunk.ChunkZ));
        if (!File.Exists(path))
            return false;

        using var file = new FileStream(path, FileMode.Open);
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var r = new BinaryReader(gzip);

        r.ReadInt32(); r.ReadInt32(); // chunk X and Z, already known from the filename

        // An old format file is written again in the new one at the next save, so saves shrink as they're played
        if (Read(r, chunk))
            chunk.NeedsSave = true;
        return true;
    }

    public static byte[] ToWireBytes(Chunk chunk)
    {
        using var raw = new MemoryStream();
        using (var gzip = new GZipStream(raw, CompressionLevel.Fastest, leaveOpen: true))
        using (var w = new BinaryWriter(gzip))
        {
            Write(w, chunk);
        }

        return raw.ToArray();
    }

    public static void FromWireBytes(Chunk chunk, byte[] gzipped)
    {
        using var mem = new MemoryStream(gzipped);
        using var gzip = new GZipStream(mem, CompressionMode.Decompress);
        using var r = new BinaryReader(gzip);

        Read(r, chunk);
    }
}
