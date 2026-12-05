using System.Linq;

namespace DCI.Items;

/// <summary>One painting's pixel size and offset in the painting sheet (16 pixels per block).</summary>
public record PaintingDef(string Name, int SizeX, int SizeY, int OffsetX, int OffsetY)
{
    public int WidthBlocks  => SizeX / 16;

    public int HeightBlocks => SizeY / 16;
}

/// <summary>Static list of all placeable painting variants (used by ItemPainting when placing a painting entity).</summary>
public static class PaintingRegistry
{
    public static readonly List<PaintingDef> All = new()
    {
        new("Small",  16,  16,  0,  0),
        new("Rogue",    32,  16,  0, 16),
        new("Big",    32,  32,  0, 32),
    };

    public static PaintingDef GetByName(string name) => All.FirstOrDefault(p => p.Name == name) ?? All[0];
}
