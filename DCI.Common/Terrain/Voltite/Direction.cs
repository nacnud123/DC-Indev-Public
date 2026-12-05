namespace DCI.Terrain.Voltite;

public enum Direction
{
    North,
    South,
    East,
    West,
    Up,
    Down
}

public static class Directions
{
    public static readonly Direction[] All =
        [Direction.North, Direction.South, Direction.East, Direction.West, Direction.Up, Direction.Down];

    public static readonly Direction[] Horizontal = [Direction.North, Direction.South, Direction.East, Direction.West];

    public static Vector3i Offset(Vector3i p, Direction d) => d switch
    {
        Direction.North => p + new Vector3i(0, 0, -1),
        Direction.South => p + new Vector3i(0, 0, 1),
        Direction.East => p + new Vector3i(1, 0, 0),
        Direction.West => p + new Vector3i(-1, 0, 0),
        Direction.Up => p + new Vector3i(0, 1, 0),
        _ => p + new Vector3i(0, -1, 0)
    };

    public static Direction Opposite(Direction d) => d switch
    {
        Direction.North => Direction.South, Direction.South => Direction.North,
        Direction.East => Direction.West, Direction.West => Direction.East,
        Direction.Up => Direction.Down, _ => Direction.Up,
    };
}