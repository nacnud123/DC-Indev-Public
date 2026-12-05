using DCI.Terrain.Blocks;

namespace DCI.Terrain;

/// <summary>A tall trunk with sloping branches, each ending in a ball of leaves</summary>
public sealed class BigOakTree
{
    private const double HEIGHT_ATTENUATION = 0.618;
    private const double BRANCH_SLOPE = 0.381;
    private const double SCALE_WIDTH = 1.0;
    private const double LEAF_DENSITY = 1.0;
    private const int LEAF_DISTANCE = 5;

    /// <summary>Furthest any block gets from the trunk horizontally; generation uses it to know which chunks a tree can touch</summary>
    public const int MAX_REACH = 8;

    private static readonly int[] Other = [2, 0, 0, 1, 2, 1];

    private readonly ITreeCanvas mC;
    private readonly Random mRng;
    private readonly bool mCheckSpace;

    private readonly int[] mBase = new int[3];
    private int mHeightLimit;
    private int mTrunkTop;
    private readonly List<int[]> mNodes = new();

    public BigOakTree(ITreeCanvas canvas, Random rng, bool checkSpace)
    {
        mC = canvas;
        mRng = rng;
        mCheckSpace = checkSpace;
    }

    public bool Grow(int x, int y, int z)
    {
        mBase[0] = x;
        mBase[1] = y;
        mBase[2] = z;
        mHeightLimit = 5 + mRng.Next(12);

        if (mCheckSpace && !FitsHere())
            return false;

        BuildNodes();
        foreach (var n in mNodes)
        {
            LeafCluster(n[0], n[1], n[2]);
        }

        PlaceLine(mBase, [x, mTrunkTop, z]);

        foreach (var n in mNodes)
        {
            if (n[3] - y >= mHeightLimit * .2)
            {
                PlaceLine([x, n[3], z], [n[0], n[1], n[2]]);
            }
        }

        return true;
    }

    private bool FitsHere()
    {
        var ground = mC.Get(mBase[0], mBase[1] - 1, mBase[2]);
        if (ground != BlockType.Grass && ground != BlockType.Dirt)
            return false;

        int blocked = CheckLine(mBase, [mBase[0], mBase[1] + mHeightLimit - 1, mBase[2]]);
        if (blocked == -1)
            return true;
        if (blocked < 6)
            return false;

        mHeightLimit = blocked;
        return true;
    }

    private void BuildNodes()
    {
        int trunk = (int)(mHeightLimit * HEIGHT_ATTENUATION);
        if (trunk >= mHeightLimit)
            trunk = mHeightLimit - 1;
        mTrunkTop = mBase[1] + trunk;

        int perLayer = Math.Max(1, (int)(1.382 + Math.Pow(LEAF_DENSITY * mHeightLimit / 13.0, 2.0)));

        int y = mBase[1] + mHeightLimit - LEAF_DISTANCE;
        int layer = y - mBase[1];

        mNodes.Clear();
        mNodes.Add([mBase[0], y, mBase[2], mTrunkTop]);
        y--;

        for (; layer >= 0; layer--, y--)
        {
            float size = LayerSize(layer);
            if (size < 0f)
                continue;

            for (int i = 0; i < perLayer; i++)
            {
                double dist = SCALE_WIDTH * size * (mRng.NextDouble() + 0.328);
                double angle = mRng.NextDouble() * 2.0 * Math.PI;
                int nx = (int)Math.Floor(dist * Math.Sin(angle) + mBase[0] + 0.5);
                int nz = (int)Math.Floor(dist * Math.Cos(angle) + mBase[2] + 0.5);

                int[] node = [nx, y, nz];
                if (mCheckSpace && CheckLine(node, [nx, y + LEAF_DISTANCE, nz]) != -1)
                    continue;

                double horizontal = Math.Sqrt(Math.Pow(mBase[0] - nx, 2) + Math.Pow(mBase[2] - nz, 2));
                int joinY = Math.Min(mTrunkTop, (int)(y - horizontal * BRANCH_SLOPE));
                if (mCheckSpace && CheckLine([mBase[0], joinY, mBase[2]], node) != -1)
                    continue;

                mNodes.Add([nx, y, nz, joinY]);
            }
        }
    }

    private float LayerSize(int layer)
    {
        if (layer < mHeightLimit * .3)
            return -1.618f;

        float half = mHeightLimit / 2f;
        float fromMiddle = half - layer;
        float width = fromMiddle == 0f ? half :
            Math.Abs(fromMiddle) >= half ? 0f : MathF.Sqrt(half * half - fromMiddle * fromMiddle);
        return width * .5f;
    }

    private void LeafCluster(int x, int y, int z)
    {
        for (int i = 0; i < LEAF_DISTANCE; i++)
        {
            float size = i == 0 || i == LEAF_DISTANCE - 1 ? 2f : 3f;
            int r = (int)(size + .618);
            float sizeSq = size * size;
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    float ax = Math.Abs(dx) + 0.5f, az = Math.Abs(dz) + 0.5f;
                    if (ax * ax + az * az <= sizeSq)
                    {
                        TreeShapes.Leaf(mC, x + dx, y + i, z + dz, (byte)TreeShape.Oak);
                    }
                }
            }
        }
    }

    private void PlaceLine(int[] a, int[] b)
    {
        foreach (var (x, y, z) in Line(a, b))
        {
            var t = mC.Get(x, y, z);
            if (t == BlockType.Leaves || !BlockRegistry.IsSolid(t))
            {
                mC.Set(x, y, z, BlockType.Wood, (byte)TreeShape.Oak);
            }
        }
    }

    private int CheckLine(int[] a, int[] b)
    {
        int steps = 0;
        foreach (var (x, y, z) in Line(a, b))
        {
            var t = mC.Get(x, y, z);
            if (t != BlockType.Air && t != BlockType.Leaves)
                return steps;
            steps++;
        }

        return -1;
    }

    private static IEnumerable<(int X, int Y, int Z)> Line(int[] a, int[] b)
    {
        int[] diff = [b[0] - a[0], b[1] - a[1], b[2] - a[2]];
        int axis = 0;
        for (int i = 1; i < 3; i++)
        {
            if (Math.Abs(diff[i]) > Math.Abs(diff[axis]))
                axis = i;
        }

        if (diff[axis] == 0)
            yield break;

        int o1 = Other[axis], o2 = Other[axis + 3];
        int step = diff[axis] > 0 ? 1 : -1;
        double s1 = diff[o1] / (double)diff[axis], s2 = diff[o2] / (double)diff[axis];

        var p = new int[3];
        for (int j = 0, end = diff[axis] + step; j != end; j += step)
        {
            p[axis] = a[axis] + j;
            p[o1] = (int)Math.Floor(a[o1] + j * s1 + 0.5);
            p[o2] = (int)Math.Floor(a[o2] + j * s2 + 0.5);
            yield return (p[0], p[1], p[2]);
        }
    }
}