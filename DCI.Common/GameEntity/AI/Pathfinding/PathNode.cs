namespace DCI.GameEntity.AI.Pathfinding;

/// <summary>One node per block position in an A* search, updated in place as cheaper paths are found</summary>
public class PathNode
{
    public int F { get; set; }

    public int G { get; set; }

    public int H { get; set; }

    public PathNode? Parent { get; set; }

    public Vector3i Position { get; set; }

    public PathNode(Vector3i position)
    {
        Position = position;
    }

    public void Reset()
    {
        F = 0;
        G = 0;
        H = 0;
        Parent = null;
    }
}
