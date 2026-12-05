namespace DCI.Core;

/// <summary>Opens game files through the active texture pack, falling back to the game's own Resources folder</summary>
public static class Assets
{
    public const string PACK_FOLDER = "texturepacks";

    private static IAssetPack? sActive;

    public static string? ActiveName => sActive?.Name;

    /// <summary>Only images come from packs; models, shaders and sounds always come from the game</summary>
    private static bool Overridable(string path) => path.EndsWith(".png", StringComparison.OrdinalIgnoreCase);

    public static Stream Open(string path)
    {
        if (sActive != null && Overridable(path) && sActive.TryOpen(Relative(path)) is { } s)
            return s;
        return File.OpenRead(path);
    }

    public static bool Exists(string path) =>
        (sActive != null && Overridable(path) && sActive.Contains(Relative(path))) || File.Exists(path);

    public static void Use(IAssetPack? pack)
    {
        sActive?.Dispose();
        sActive = pack;
    }

    /// <summary>"Resources/Entities/Cow/x.png" to "entities/cow/x.png"; packs are matched ignoring case</summary>
    private static string Relative(string path)
    {
        var p = path.Replace('\\', '/');
        if (p.StartsWith("Resources/", StringComparison.OrdinalIgnoreCase))
            p = p["Resources/".Length..];
        return p.ToLowerInvariant();
    }
}

/// <summary>A texture pack's files, looked up by lower case path relative to Resources</summary>
public interface IAssetPack : IDisposable
{
    string Name { get; }
    Stream? TryOpen(string relativeLower);
    bool Contains(string relativeLower);
}