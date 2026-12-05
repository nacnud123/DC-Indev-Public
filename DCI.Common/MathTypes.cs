namespace DCI;

/// <summary>Integer 3D vector for block and chunk coordinates.</summary>
public struct Vector3i : IEquatable<Vector3i>
{
    public int X, Y, Z;
    public Vector3i(int x, int y, int z)
    {
        X = x;
        Y = y;
        Z = z;
    }
    public static Vector3i Zero => new(0, 0, 0);
    public static Vector3i operator +(Vector3i a, Vector3i b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vector3i operator -(Vector3i a, Vector3i b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static bool operator ==(Vector3i a, Vector3i b) => a.X == b.X && a.Y == b.Y && a.Z == b.Z;
    public static bool operator !=(Vector3i a, Vector3i b) => !(a == b);
    public bool Equals(Vector3i other) => this == other;
    public override bool Equals(object? obj) => obj is Vector3i v && this == v;
    public override int GetHashCode() => HashCode.Combine(X, Y, Z);
    public override string ToString() => $"({X}, {Y}, {Z})";
    public System.Numerics.Vector3 ToVector3() => new(X, Y, Z);
    public static implicit operator System.Numerics.Vector3(Vector3i v) => new(v.X, v.Y, v.Z);
}

/// <summary>Integer 2D vector for chunk grid coordinates, used as an immutable key.</summary>
public readonly struct Vector2i : IEquatable<Vector2i>
{
    public readonly int X, Y;
    public Vector2i(int x, int y)
    {
        X = x;
        Y = y;
    }
    public static Vector2i Zero => new(0, 0);
    public static bool operator ==(Vector2i a, Vector2i b) => a.X == b.X && a.Y == b.Y;
    public static bool operator !=(Vector2i a, Vector2i b) => !(a == b);
    public bool Equals(Vector2i other) => this == other;
    public override bool Equals(object? obj) => obj is Vector2i v && this == v;
    public override int GetHashCode() => HashCode.Combine(X, Y);
    public override string ToString() => $"({X}, {Y})";
}
