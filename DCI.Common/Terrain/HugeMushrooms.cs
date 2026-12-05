using DCI.Terrain.Blocks;

namespace DCI.Terrain;

/// <summary>A huge mushroom: a stem with a flat brown cap or a red dome; works on any ITreeCanvas</summary>
public static class HugeMushrooms
{
    public const int RADIUS = 3;

    public static bool Grow(ITreeCanvas c, int x, int y, int z, bool red, Random rng)
    {
        int height = 4 + rng.Next(3);
        int top = y + height;
        if (y < 1 || top + 1 >= Chunk.HEIGHT)
            return false;

        // Room to grow: just the stem column low down, the whole cap area higher up
        for (int cy = y; cy <= top + 1; cy++)
        {
            int r = cy <= y + 3 ? 0 : RADIUS;
            for (int cx = x - r; cx <= x + r; cx++)
            {
                for (int cz = z - r; cz <= z + r; cz++)
                {
                    var b = c.Get(cx, cy, cz);
                    if (b != BlockType.Air && b != BlockType.Leaves &&
                        !(cx == x && cz == z && cy == y && IsSmallMushroom(b)))
                        return false;
                }
            }
        }

        var ground = c.Get(x, y - 1, z);
        if (ground != BlockType.Dirt && ground != BlockType.Grass)
            return false;

        c.Set(x, y - 1, z, BlockType.Dirt, 0);
        var type = red ? BlockType.HugeRedMushroom : BlockType.HugeBrownMushroom;

        for (int cy = red ? top - 3 : top; cy <= top; cy++)
        {
            int r = red ? (cy < top ? 2 : 1) : RADIUS;
            bool cutCorners = !red || cy < top;

            for (int cx = x - r; cx <= x + r; cx++)
            {
                for (int cz = z - r; cz <= z + r; cz++)
                {
                    bool westEdge = cx == x - r,
                        eastEdge = cx == x + r,
                        northEdge = cz == z - r,
                        southEdge = cz == z + r;
                    if (cutCorners && (westEdge || eastEdge) && (northEdge || southEdge))
                        continue;

                    int meta = 5;
                    if (westEdge)
                        meta -= 1;

                    if (eastEdge)
                        meta += 1;

                    if (northEdge)
                        meta -= 3;

                    if (southEdge)
                        meta += 3;

                    // Beside a cut corner the block turns the corner itself
                    if (cutCorners)
                    {
                        if ((cx == x - r + 1 && northEdge) || (westEdge && cz == z - r + 1))
                            meta = 1;

                        if ((cx == x + r - 1 && northEdge) || (eastEdge && cz == z - r + 1))
                            meta = 3;

                        if ((cx == x - r + 1 && southEdge) || (westEdge && cz == z + r - 1))
                            meta = 7;

                        if ((cx == x + r - 1 && southEdge) || (eastEdge && cz == z + r - 1))
                            meta = 9;
                    }

                    // Under the top, a block that isn't on an edge is the cap's inside
                    if (meta == BlockHugeMushroom.CAP_TOP_ONLY && cy < top)
                        meta = BlockHugeMushroom.PORES;

                    if (!BlockRegistry.Get(c.Get(cx, cy, cz)).BlocksLight)
                    {
                        c.Set(cx, cy, cz, type, (byte)meta);
                    }
                }
            }
        }

        for (int cy = y; cy < top; cy++)
        {
            if (!BlockRegistry.Get(c.Get(x, cy, z)).BlocksLight)
            {
                c.Set(x, cy, z, type, BlockHugeMushroom.STEM);
            }
        }

        return true;
    }

    private static bool IsSmallMushroom(BlockType b) => b is BlockType.BrownMushroom or BlockType.RedMushroom;
}