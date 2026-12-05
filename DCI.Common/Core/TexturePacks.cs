namespace DCI.Core;

/// <summary>One entry in the menu. Id is the folder or zip name, which is what's saved; Name is pack.txt's, for display.
/// Open makes the pack itself only when it's chosen.</summary>
public sealed record PackInfo(string Id, string Name, string Author, string Description, string? IconPath, Func<IAssetPack> Open);

public static class TexturePacks
{
    public static List<PackInfo> Scan()
    {
        Directory.CreateDirectory(Assets.PACK_FOLDER);
        var found = new List<PackInfo>();

        foreach (var dir in Directory.EnumerateDirectories(Assets.PACK_FOLDER))
        {
            string name = Path.GetFileName(dir);
            var meta = ReadMeta(File.Exists(Path.Combine(dir, "pack.txt")) ? File.ReadAllLines(Path.Combine(dir, "pack.txt")) : []);
            found.Add(new PackInfo(name, meta.GetValueOrDefault("Name", name), meta.GetValueOrDefault("Author", ""),
                meta.GetValueOrDefault("Description", ""), Path.Combine(dir, "pack.png"), () => new FolderPack(dir, name)));
        }

        foreach (var zip in Directory.EnumerateFiles(Assets.PACK_FOLDER, "*.zip"))
        {
            string name = Path.GetFileNameWithoutExtension(zip);
            // Reading pack.txt out of the zip means opening it once here; it's small and only happens on this screen
            using var pack = new ZipPack(zip, name);
            string[] lines = [];
            if (pack.TryOpen("pack.txt") is { } s)
            {
                using (var reader = new StreamReader(s))
                {
                    lines = reader.ReadToEnd().Split('\n');
                }
            }
            var meta = ReadMeta(lines);
            found.Add(new PackInfo(name, meta.GetValueOrDefault("Name", name), meta.GetValueOrDefault("Author", ""),
                meta.GetValueOrDefault("Description", ""), null, () => new ZipPack(zip, name)));
        }

        return found.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static PackInfo? Find(string id) =>
        string.IsNullOrEmpty(id) ? null : Scan().FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    private static Dictionary<string, string> ReadMeta(IEnumerable<string> lines)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines)
        {
            int eq = line.IndexOf('=');
            if (eq > 0)
                d[line[..eq].Trim()] = line[(eq + 1)..].Trim();
        }
        return d;
    }
}