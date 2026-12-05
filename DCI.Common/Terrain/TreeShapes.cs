namespace DCI.Terrain;

public interface ITreeCanvas
{
    BlockType Get(int x, int y, int z);
    void Set(int x, int y, int z, BlockType block, byte metadata);
}

public class TreeShapes
{
    public static byte Species(TreeShape shape) => (byte)shape;

    public static int MaxRadius(TreeShape shape) => shape is TreeShape.Spruce ? 3 : 2;

    public static void Grow(ITreeCanvas c, TreeShape shape, int x, int baseY, int z, Random rng)
    {
        byte species = Species(shape);
        
        switch (shape)
        {
            case TreeShape.Spruce: Spruce(c, x, baseY, z, species, rng); break;
            case TreeShape.Birch: Broadleaf(c, x, baseY, z, 5 + rng.Next(3), species, rng); break;
            default: Broadleaf(c, x, baseY, z, 4 + rng.Next(3), species, rng); break;
        }
    }

    private static void Broadleaf(ITreeCanvas c, int x, int baseY, int z, int height, byte species, Random rng)
    {
        int top = baseY + height;
        for (int y = top - 3; y <= top; y++)
        {
            int layer = y - top;
            int r = 1 - layer / 2;
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    bool corner = Math.Abs(dx) == r && Math.Abs(dz) == r;
                    if(corner && (rng.Next(2) == 0 || layer == 0))
                        continue;
                    Leaf(c, x + dx, y, z + dz, species);
                }
            }
        }

        Trunk(c, x, baseY, z, height, species);
    }

    private static void Spruce(ITreeCanvas c, int x, int baseY, int z, byte species, Random rng)
    {
        int height = rng.Next(4) + 6;
        int bare = 1 + rng.Next(2);
        int maxR = 2 + rng.Next(2);
        int r = rng.Next(2), step = 1, reset = 0;

        for (int i = 0; i <= height - bare; i++)
        {
            Ring(c, x, baseY + height - i, z, r, species);
            if (r >= step)
            {
                r = reset;
                reset = 1;
                step = Math.Min(step + 1, maxR);
            }
            else
            {
                r++;
            }
        }

        Trunk(c, x, baseY, z, height - rng.Next(3), species);
    }

    private static void Ring(ITreeCanvas c, int x, int y, int z, int r, byte species)
    {
        for (int dx = -r; dx <= r; dx++)
        {
            for (int dz = -r; dz <= r; dz++)
            {
                if (r == 0 || Math.Abs(dx) != r || Math.Abs(dz) != r)
                {
                    Leaf(c, x + dx, y, z + dz, species);
                }
            }
        }
    }

    internal static void Leaf(ITreeCanvas c, int x, int y, int z, byte species)
    {
        if(c.Get(x, y, z) is BlockType.Air or BlockType.Leaves or BlockType.GrassTuft)
        {
            c.Set(x, y, z, BlockType.Leaves, species);
        }
    }

    private static void Trunk(ITreeCanvas c, int x, int baseY, int z, int height, byte species)
    {
        c.Set(x, baseY - 1, z, BlockType.Dirt, 0);
        for (int i = 0; i < height; i++)
        {
            if(c.Get(x, baseY + i, z) is BlockType.Air or BlockType.Leaves or BlockType.Sapling)
            {
                c.Set(x, baseY + i, z, BlockType.Wood, species);
            }
        }
    }
}