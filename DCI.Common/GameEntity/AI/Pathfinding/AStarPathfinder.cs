using System;
using System.Collections.Generic;

using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.GameEntity.AI.Pathfinding;

/// <summary>A* over block positions (8 directions plus single block steps up and down); reuses its working sets, so each AI owns one</summary>
public class AStarPathfinder
{
    private const int MAX_ITERATIONS = 200;

    private readonly Dictionary<Vector3i, PathNode> mNodeCache = new();
    private readonly HashSet<Vector3i> mClosedSet = new();
    private readonly PriorityQueue<PathNode, int> mOpenQueue = new();
    /// <summary>Mirrors mOpenQueue for quick membership checks, since PriorityQueue can't look items up and may hold stale duplicates</summary>
    private readonly HashSet<Vector3i> mOpenSet = new();
    private readonly List<PathNode> mNeighbourBuffer = new(6);

    /// <summary>8 directions (4 straight, 4 diagonal), index matched with DZ; diagonals need both flanking cells walkable</summary>
    private static readonly int[] DX = { -1, 1, 0, 0, -1, -1, 1, 1 };
    private static readonly int[] DZ = { 0, 0, -1, 1, -1, 1, -1, 1 };

    /// <summary>A* with an octile heuristic; returns a Stack with the next step on top, or null if unreachable</summary>
    public Stack<Vector3i>? FindPath(World world, Vector3i start, Vector3i goal)
    {
        mNodeCache.Clear();
        mClosedSet.Clear();
        mOpenQueue.Clear();
        mOpenSet.Clear();

        var startNode = GetOrCreateNode(start);
        startNode.H = CalculateHeuristic(start, goal);
        startNode.F = startNode.H; // G=0 at the start, so F = H
        mOpenQueue.Enqueue(startNode, startNode.F);
        mOpenSet.Add(start);

        int iterations = 0;
        // Closest node to the goal so far, so an unreachable goal still gives a path toward it
        PathNode bestNode = startNode;

        while (mOpenSet.Count > 0 && iterations < MAX_ITERATIONS)
        {
            // Stale duplicates can remain in the queue; removing from mOpenSet keeps membership right
            var current = mOpenQueue.Dequeue();
            mOpenSet.Remove(current.Position);

            // Already closed means a stale duplicate; skip it without using an iteration
            if (mClosedSet.Contains(current.Position))
                continue;

            iterations++;

            if (current.Position == goal)
                return BuildPath(current, start);

            if (current.H < bestNode.H)
                bestNode = current;

            mClosedSet.Add(current.Position);

            FindNeighbours(world, current.Position, start);

            foreach (var neighbour in mNeighbourBuffer)
            {
                if (mClosedSet.Contains(neighbour.Position))
                    continue;

                int tentativeG = current.G + CalculateGScore(neighbour.Position, current.Position);

                if (mOpenSet.Contains(neighbour.Position))
                {
                    // Already queued: update only if this path is cheaper
                    if (tentativeG < neighbour.G)
                    {
                        neighbour.Parent = current;
                        neighbour.G = tentativeG;
                        neighbour.F = neighbour.G + neighbour.H;
                        // Enqueue again with the new priority; the old entry goes stale
                        mOpenQueue.Enqueue(neighbour, neighbour.F);
                    }
                }
                else
                {
                    neighbour.Parent = current;
                    neighbour.G = tentativeG;
                    neighbour.H = CalculateHeuristic(neighbour.Position, goal);
                    neighbour.F = neighbour.G + neighbour.H;
                    mOpenQueue.Enqueue(neighbour, neighbour.F);
                    mOpenSet.Add(neighbour.Position);
                }
            }
        }

        // Goal not reached: path toward the closest visited node instead
        return bestNode.Position == start ? null : BuildPath(bestNode, start);
    }

    public Vector3 ComputeDirection(World world, Vector3i start, Vector3i goal)
    {
        var path = FindPath(world, start, goal);

        if (path == null || path.Count == 0)
            return Vector3.Zero;

        Vector3i nextPos = path.Peek();
        return new Vector3(
            nextPos.X - start.X,
            nextPos.Y - start.Y,
            nextPos.Z - start.Z
        );
    }

    /// <summary>Neighbours at the same Y, or a step up or down when the flat cell isn't walkable; written to mNeighbourBuffer</summary>
    private void FindNeighbours(World world, Vector3i parentPosition, Vector3i start)
    {
        mNeighbourBuffer.Clear();

        for (int i = 0; i < DX.Length; i++)
        {
            // A diagonal is only allowed when both flanking straight cells are walkable, so mobs can't cut through gaps
            if (i >= 4)
            {
                var flank1 = new Vector3i(parentPosition.X + DX[i], parentPosition.Y, parentPosition.Z);
                var flank2 = new Vector3i(parentPosition.X, parentPosition.Y, parentPosition.Z + DZ[i]);
                if (!IsWalkable(world, flank1) || !IsWalkable(world, flank2))
                    continue;
            }

            Vector3i neighbourPos = new(
                parentPosition.X + DX[i],
                parentPosition.Y,
                parentPosition.Z + DZ[i]
            );

            if (neighbourPos == start)
                continue;

            if (IsWalkable(world, neighbourPos))
            {
                mNeighbourBuffer.Add(GetOrCreateNode(neighbourPos));
            }
            else if (i < 4)
            {
                // Steps up and down are straight moves only; both are tried since either may be possible
                Vector3i stepUpPos = new(neighbourPos.X, neighbourPos.Y + 1, neighbourPos.Z);
                if (IsWalkable(world, stepUpPos))
                {
                    mNeighbourBuffer.Add(GetOrCreateNode(stepUpPos));
                }

                Vector3i stepDownPos = new(neighbourPos.X, neighbourPos.Y - 1, neighbourPos.Z);
                if (IsWalkable(world, stepDownPos))
                {
                    mNeighbourBuffer.Add(GetOrCreateNode(stepDownPos));
                }
            }
        }
    }

    private bool IsWalkable(World world, Vector3i position)
    {
        float? ground = Physics.CollisionHeight(world, position.X, position.Y - 1, position.Z);
        if (ground == null ? world.GetBlock(position.X, position.Y - 1, position.Z) != BlockType.Water : ground > 1f)
            return false;

        return IsPassable(world, position.X, position.Y, position.Z)
               && IsPassable(world, position.X, position.Y + 1, position.Z);
    }

    private static bool IsPassable(World world, int x, int y, int z)
    {
        var type = world.GetBlock(x, y, z);
        return Physics.CollisionHeight(world, x, y, z) == null && !BlockRegistry.Get(type).IsFluid && type != BlockType.Fire;
    }

    /// <summary>10 per step (14 diagonal), plus 5 for any change in height to favour flat routes</summary>
    private int CalculateGScore(Vector3i neighbour, Vector3i current)
    {
        int dx = Math.Abs(current.X - neighbour.X);
        int dz = Math.Abs(current.Z - neighbour.Z);
        int gScore = (dx != 0 && dz != 0) ? 14 : 10;

        int dy = Math.Abs(current.Y - neighbour.Y);
        if (dy > 0)
            gScore += 5;
        return gScore;
    }

    /// <summary>Octile distance, 10 per straight and 14 per diagonal step, plus height separately</summary>
    private int CalculateHeuristic(Vector3i from, Vector3i to)
    {
        int dx = Math.Abs(from.X - to.X);
        int dz = Math.Abs(from.Z - to.Z);
        int dy = Math.Abs(from.Y - to.Y);

        int horizontal = 10 * (dx + dz) - 6 * Math.Min(dx, dz);
        return horizontal + dy * 10;
    }

    private Stack<Vector3i> BuildPath(PathNode goalNode, Vector3i start)
    {
        Stack<Vector3i> path = new();
        var current = goalNode;

        while (current.Position != start)
        {
            path.Push(current.Position);
            if (current.Parent == null)
                break;
            current = current.Parent;
        }

        return path;
    }

    /// <summary>Gets or creates the cached PathNode for a position; reusing by position is what makes the "update G if cheaper" logic correct</summary>
    private PathNode GetOrCreateNode(Vector3i position)
    {
        if (mNodeCache.TryGetValue(position, out PathNode? node))
            return node;

        node = new PathNode(position);
        mNodeCache[position] = node;
        return node;
    }

    public void ClearCache()
    {
        mNodeCache.Clear();
    }
}
