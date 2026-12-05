using DCI.Terrain.Blocks;

namespace DCI.Terrain;

/// <summary>Links portals across dimensions, an old one within 128 blocks or a new frame</summary>
public static class PortalGenerator
{
    private const int LINK_RADIUS = 128;
    private const int FIND_RADIUS = 16;
    private const int BUILD_RADIUS = 16;
    private const int LEDGE_MIN_Y = 70, LEDGE_MAX_Y = Chunk.HEIGHT - 10;

    private static readonly Random sRng = new();

    public static Vector3 LinkTarget(World world, Vector3 near) =>
        world.Portals.Nearest(near, LINK_RADIUS) is { } cell ? new Vector3(cell.X + 0.5f, cell.Y, cell.Z + 0.5f) : near;

    /// <summary>Where to stand in a portal near target, building one if none is there. Load around target first.</summary>
    public static Vector3 FindOrCreatePortal(World world, Vector3 target)
    {
        if (FindPortal(world, target) is { } found)
            return found;

        BuildPortal(world, target);
        return FindPortal(world, target) ?? target;
    }

    private static Vector3? FindPortal(World world, Vector3 near)
    {
        int cx = (int)MathF.Floor(near.X), cz = (int)MathF.Floor(near.Z);
        double best = -1;
        Vector3i at = default;

        for (int x = cx - FIND_RADIUS; x <= cx + FIND_RADIUS; x++)
        {
            for (int z = cz - FIND_RADIUS; z <= cz + FIND_RADIUS; z++)
            {
                for (int y = Chunk.HEIGHT - 1; y >= 0; y--)
                {
                    if (world.GetBlock(x, y, z) != BlockType.NetherPortal)
                        continue;

                    while (world.GetBlock(x, y - 1, z) == BlockType.NetherPortal)
                    {
                        y--;
                    }

                    double d = Sq(x + 0.5 - near.X) + Sq(y + 0.5 - near.Y) + Sq(z + 0.5 - near.Z);
                    if (best < 0 || d < best)
                    {
                        best = d;
                        at = new Vector3i(x, y, z);
                    }
                }
            }
        }

        if (best < 0)
            return null;

        float px = at.X + 0.5f, pz = at.Z + 0.5f;
        if (world.GetBlock(at.X - 1, at.Y, at.Z) == BlockType.NetherPortal) px -= 0.5f;
        if (world.GetBlock(at.X + 1, at.Y, at.Z) == BlockType.NetherPortal) px += 0.5f;
        if (world.GetBlock(at.X, at.Y, at.Z - 1) == BlockType.NetherPortal) pz -= 0.5f;
        if (world.GetBlock(at.X, at.Y, at.Z + 1) == BlockType.NetherPortal) pz += 0.5f;
        return new Vector3(px, at.Y, pz);
    }

    /// <summary>Nearest dry spot within 16 blocks, else a ledge in the air</summary>
    private static void BuildPortal(World world, Vector3 near)
    {
        int ex = (int)MathF.Floor(near.X), ey = (int)MathF.Floor(near.Y), ez = (int)MathF.Floor(near.Z);
        int bx = ex, by = ey, bz = ez, turn = 0;
        double best = -1;
        int start = sRng.Next(4);

        for (int pass = 0; pass < 2 && best < 0; pass++)
        {
            int turns = pass == 0 ? 4 : 2, depth = pass == 0 ? 3 : 1;

            for (int x = ex - BUILD_RADIUS; x <= ex + BUILD_RADIUS; x++)
            {
                for (int z = ez - BUILD_RADIUS; z <= ez + BUILD_RADIUS; z++)
                {
                    for (int y = Chunk.HEIGHT - 1; y >= 0; y--)
                    {
                        if (world.GetBlock(x, y, z) != BlockType.Air)
                            continue;

                        while (y > 0 && world.GetBlock(x, y - 1, z) == BlockType.Air)
                        {
                            y--;
                        }

                        for (int t = start; t < start + turns; t++)
                        {
                            int tryTurn = pass == 0 ? t % 4 : t % 2;
                            if (!Fits(world, x, y, z, tryTurn, depth))
                                break;

                            double d = Sq(x + 0.5 - near.X) + Sq(y + 0.5 - near.Y) + Sq(z + 0.5 - near.Z);
                            if (best < 0 || d < best)
                            {
                                best = d;
                                (bx, by, bz, turn) = (x, y, z, tryTurn);
                            }
                        }
                    }
                }
            }
        }

        var (ax, az) = Axis(turn);
        if (best < 0)
        {
            by = Math.Clamp(by, LEDGE_MIN_Y, LEDGE_MAX_Y);
            for (int side = -1; side <= 1; side++)
            {
                for (int w = 1; w < 3; w++)
                {
                    for (int h = -1; h < 3; h++)
                    {
                        Set(world, bx + (w - 1) * ax + side * az, by + h, bz + (w - 1) * az - side * ax,
                            h < 0 ? BlockType.Obsidian : BlockType.Air);
                    }
                }
            }
        }

        for (int w = 0; w < 4; w++)
        {
            for (int h = -1; h < 4; h++)
            {
                bool edge = w == 0 || w == 3 || h == -1 || h == 3;
                Set(world, bx + (w - 1) * ax, by + h, bz + (w - 1) * az, edge ? BlockType.Obsidian : BlockType.NetherPortal);
            }
        }
    }

    private static bool Fits(World world, int x, int y, int z, int turn, int depth)
    {
        var (ax, az) = Axis(turn);
        for (int d = 0; d < depth; d++)
        {
            for (int w = 0; w < 4; w++)
            {
                for (int h = -1; h < 4; h++)
                {
                    var block = world.GetBlock(x + (w - 1) * ax + d * az, y + h, z + (w - 1) * az - d * ax);
                    if (h < 0 ? !BlockRegistry.IsSolid(block) : block != BlockType.Air)
                        return false;
                }
            }
        }

        return true;
    }

    private static (int X, int Z) Axis(int turn)
    {
        int ax = turn % 2, az = 1 - ax;
        return turn % 4 >= 2 ? (-ax, -az) : (ax, az);
    }

    /// <summary>SetBlock alone doesn't mark the chunk for saving</summary>
    private static void Set(World world, int x, int y, int z, BlockType type)
    {
        world.SetBlock(x, y, z, type);
        world.SetChunkAsModified(x, y, z);
    }

    private static double Sq(double v) => v * v;
}