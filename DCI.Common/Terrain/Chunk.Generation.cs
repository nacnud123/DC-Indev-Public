namespace DCI.Terrain;

public partial class Chunk
{
    internal List<Vector3i>? PendingBlockTicks;

    internal List<Vector3i>? PendingSkyLightSeeds;

    /// <summary>Raw block write for generation and loading on a worker: no dirty marking, since a new chunk starts dirty</summary>
    public void SetBlockGenerating(int x, int y, int z, BlockType type)
    {
        if (x < 0 || x >= WIDTH || y < 0 || y >= HEIGHT || z < 0 || z >= DEPTH)
            return;

        int index = GetIndex(x, y, z);
        TrackSpongeChange((BlockType)mBlocks[index], type);
        mBlocks[index] = (byte)type;
    }

    public void SetMetadataGenerating(int x, int y, int z, byte value)
    {
        if (x < 0 || x >= WIDTH || y < 0 || y >= HEIGHT || z < 0 || z >= DEPTH)
            return;

        int index = GetIndex(x, y, z), byteIndex = index / 2;
        if ((index & 1) == 0) mMetadata[byteIndex] = (byte)((mMetadata[byteIndex] & 0xF0) | (value & 0x0F));
        else                  mMetadata[byteIndex] = (byte)((mMetadata[byteIndex] & 0x0F) | ((value & 0x0F) << 4));
    }
}
