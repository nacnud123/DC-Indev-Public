namespace DCI.Terrain.Voltite;

public static class Facing6
{
    public static Direction ToDirection(int facing) => Directions.All[Math.Clamp(facing, 0, 5)];

    public static int FromDirection(Direction d) => Array.IndexOf(Directions.All, d);

    public static byte TowardPlayer(Vector3 lookDir)
    {
        var back = -lookDir;
        float ax = MathF.Abs(back.X), ay = Math.Abs(back.Y), az = MathF.Abs(back.Z);

        Direction d;
        if (ay >= ax && ay >= az)
            d = back.Y > 0 ? Direction.Up : Direction.Down;
        else if (ax >= az)
            d = back.X > 0 ? Direction.East : Direction.West;
        else
            d = back.Z > 0 ? Direction.South : Direction.North;

        return (byte)FromDirection(d);
    }

    public static Vector3i Offset(Vector3i p, int facing) => Directions.Offset(p, ToDirection(facing));

    public static Vector3 ToVector(int facing) => ToDirection(facing) switch
    {
        Direction.North => new Vector3(0, 0, -1),
        Direction.South => new Vector3(0, 0, 1),
        Direction.East => new Vector3(1, 0, 0),
        Direction.West => new Vector3(-1, 0, 0),
        Direction.Up => new Vector3(0, 1, 0),
        _ => new Vector3(0, -1, 0)
    };
}