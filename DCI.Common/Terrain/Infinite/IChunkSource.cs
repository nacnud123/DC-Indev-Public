namespace DCI.Terrain.Infinite;

public interface IChunkSource
{
    void RequestChunk(ChunkCoord coord);
    bool TryDequeueCompleted(out Chunk chunk);

    /// <summary>False on a multiplayer client, which must not write the server's chunks to the local save folder.</summary>
    bool PersistsToDisk => true;

    string? SaveDirectory => null;
}