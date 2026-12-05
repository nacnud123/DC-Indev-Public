using System.IO.Compression;

namespace DCI.Core;

/// <summary>A pack in a folder; its files are indexed once so lookups ignore case on every OS</summary>
public sealed class FolderPack : IAssetPack
{
    private readonly Dictionary<string, string> mFiles = new();

    public string Name { get; }

    public FolderPack(string dir, string name)
    {
        Name = name;
        foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
        {
            mFiles[Path.GetRelativePath(dir, f).Replace('\\', '/').ToLowerInvariant()] = f;
        }
    }

    public Stream? TryOpen(string rel) => mFiles.TryGetValue(rel, out var f) ? File.OpenRead(f) : null;
    public bool Contains(string rel) => mFiles.ContainsKey(rel);

    public void Dispose()
    {
    }
}

/// <summary>A pack in a zip, kept open while it's active</summary>
public sealed class ZipPack : IAssetPack
{
    private readonly ZipArchive mZip;
    private readonly Dictionary<string, ZipArchiveEntry> mEntries = new();

    public string Name { get; }

    public ZipPack(string path, string name)
    {
        Name = name;
        mZip = ZipFile.OpenRead(path);
        string root = CommonRoot(mZip);
        foreach (var e in mZip.Entries)
        {
            if (e.FullName.EndsWith('/'))
                continue;
            mEntries[e.FullName[root.Length..].Replace('\\', '/').ToLowerInvariant()] = e;
        }
    }

    /// <summary>Copied into memory, since stb_image wants a seekable stream and a zip entry's isn't</summary>
    public Stream? TryOpen(string rel)
    {
        if (!mEntries.TryGetValue(rel, out var e))
            return null;
        var ms = new MemoryStream((int)e.Length);
        using (var s = e.Open())
        {
            s.CopyTo(ms);
        }
        ms.Position = 0;
        return ms;
    }

    public bool Contains(string rel) => mEntries.ContainsKey(rel);
    public void Dispose() => mZip.Dispose();

    /// <summary>Zips made by right-clicking a folder put everything under "Pack Name/"; that prefix is dropped</summary>
    private static string CommonRoot(ZipArchive zip)
    {
        var first = zip.Entries.FirstOrDefault(e => !e.FullName.EndsWith('/'))?.FullName;
        if (first == null || !first.Contains('/'))
            return "";
        var top = first[..(first.IndexOf('/') + 1)];
        return zip.Entries.All(e => e.FullName.StartsWith(top)) ? top : "";
    }
}