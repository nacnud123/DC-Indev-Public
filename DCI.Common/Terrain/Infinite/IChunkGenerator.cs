namespace DCI.Terrain.Infinite;

public interface IChunkGenerator
{
    void Generate(Chunk chunk, int chunkX, int chunkZ);
    void BuildBiomeCaches(Chunk chunk, int coordX, int coordZ);
}