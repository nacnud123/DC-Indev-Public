namespace DCI.Terrain;

public sealed class PortalIndex
{
    private const string FILE_NAME = "portals.txt";

    private readonly HashSet<Vector3i> mCells = new();
    private readonly string? mPath;
    private bool mIsDirty;

    public PortalIndex(string? saveDirectory)
    {
        if(saveDirectory == null)
            return;

        mPath = Path.Combine(saveDirectory, FILE_NAME);
        if(!File.Exists(mPath))
            return;

        foreach (var line in File.ReadAllLines(mPath))
        {
            var p = line.Split(' ');
            if (p.Length == 3 && int.TryParse(p[0], out int x) && int.TryParse(p[1], out int y) &&
                int.TryParse(p[2], out int z))
            {
                mCells.Add(new Vector3i(x, y, z));
            }
        }
    }

    public void Add(Vector3i cell) => mIsDirty |= mCells.Add(cell);

    public void Remove(Vector3i cell) => mIsDirty |= mCells.Remove(cell);

    public Vector3i? Nearest(Vector3 near, int radius)
    {
        int cx = (int)MathF.Floor(near.X), cz = (int)MathF.Floor(near.Z);
        Vector3i? best = null;
        float bestDist = float.MaxValue;

        foreach (var c in mCells)
        {
            if(Math.Abs(c.X - cx) > radius || Math.Abs(c.Z  - cz) > radius)
                continue;

            float d = Vector3.DistanceSquared(new Vector3(c.X + .5f, c.Y + .5f, c.Z + .5f), near);
            if (d < bestDist)
            {
                bestDist = d;
                best = c;
            }
        }

        return best;
    }
    
    public void Save()
    {
        if (mPath == null || !mIsDirty)
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(mPath)!);
        File.WriteAllLines(mPath, mCells.Select(c => $"{c.X} {c.Y} {c.Z}"));
        mIsDirty = false;
    }
}