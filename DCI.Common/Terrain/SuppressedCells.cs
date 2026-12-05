namespace DCI.Terrain;

public static class SuppressedCells
{
    private static readonly HashSet<Vector3i> Cells = new();

    public static bool HasAny => Cells.Count > 0;

    public static bool Contains(int x, int y, int z) => Cells.Contains(new Vector3i(x, y, z));

    public static void Add(World world, Vector3i p)
    {
        Cells.Add(p);
        world.MarkChunkDirtyAt(p.X, p.Z);
    }

    public static void Remove(World world, Vector3i p)
    {
        if(Cells.Remove(p))
        {
            world.MarkChunkDirtyAt(p.X, p.Z);
        }
    }

    /// <summary>Piston bases drawn extended while their arm slides back in, though the world already says retracted</summary>
    private static readonly HashSet<Vector3i> HeldExtended = new();

    public static bool IsHeldExtended(int x, int y, int z) =>
        HeldExtended.Count > 0 && HeldExtended.Contains(new Vector3i(x, y, z));

    public static void HoldExtended(World world, Vector3i p)
    {
        HeldExtended.Add(p);
        world.MarkChunkDirtyAt(p.X, p.Z);
    }

    public static void ReleaseExtended(World world, Vector3i p)
    {
        if (HeldExtended.Remove(p))
        {
            world.MarkChunkDirtyAt(p.X, p.Z);
        }
    }
}