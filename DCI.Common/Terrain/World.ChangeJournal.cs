using DCI.Terrain.Infinite;

namespace DCI.Terrain;

public partial class World
{
    /// <summary>Every block change since the last flush, one entry per position; null until a host asks, so singleplayer pays nothing.</summary>
    private Dictionary<Vector3i, (BlockType type, byte metadata)>? mChangeJournal;

    public void BeginJournalling() => mChangeJournal ??= new();

    internal void RecordChange(int x, int y, int z, BlockType type, byte metadata)
    {
        if (mChangeJournal == null)
            return;

        // The last write per position wins, so several changes in one tick send one packet
        mChangeJournal[new Vector3i(x, y, z)] = (type, metadata);
    }

    public IEnumerable<IGrouping<ChunkCoord, KeyValuePair<Vector3i, (BlockType type, byte metadata)>>> DrainChanges()
    {
        if (mChangeJournal == null || mChangeJournal.Count == 0)
            yield break;

        var snapshot = mChangeJournal;
        mChangeJournal = new();

        foreach (var group in snapshot.GroupBy(kv => ChunkCoord.FromWorldBlock(kv.Key.X, kv.Key.Z)))
        {
            yield return group;
        }
    }
}