using DCI.Rendering;
using DCI.Saving;
using DCI.Terrain.Blocks;
using DCI.Terrain.Blocks.Interaction;
using DCI.Terrain.Blocks.Voltite;
using DCI.Terrain.Voltite;

namespace DCI.Terrain;

/// <summary>A 16x128x16 piece of the world: blocks in a flat byte array, light and metadata as 4 bit nibbles two per byte</summary>
public partial class Chunk
{
    public const int WIDTH = 16;
    public const int HEIGHT = 128;
    public const int DEPTH = 16;

    public const int MAX_LIGHT = 15;

    private const int VOLUME = WIDTH * HEIGHT * DEPTH;

    /// <summary>Water/lava's visible top surface sits at 14/16 of a block (a "meniscus") rather than a full slab</summary>
    private const float WATER_SURFACE_HEIGHT = 14f / 16f;

    /// <summary>The 6 cube face directions, for face culling and facing textures</summary>
    internal enum Face
    {
        Front,
        Back,
        Top,
        Bottom,
        Right,
        Left
    }

    private static readonly (Face face, int dx, int dy, int dz)[] FaceDirections =
    [
        (Face.Front, 0, 0, 1),
        (Face.Back, 0, 0, -1),
        (Face.Top, 0, 1, 0),
        (Face.Bottom, 0, -1, 0),
        (Face.Right, 1, 0, 0),
        (Face.Left, -1, 0, 0)
    ];

    public int ChunkX { get; }
    public int ChunkZ { get; }

    private readonly byte[] mBlocks;

    /// <summary>Sky light, block light and metadata as 4 bit nibbles; block light has one array per colour channel</summary>
    private readonly byte[] mSkyLightLevels;
    private readonly byte[] mMetadata;
    private readonly byte[] mBlockLightR, mBlockLightG, mBlockLightB;

    private readonly World mWorld;

    /// <summary>Three meshes: opaque, translucent (water, glass) and lava, which gets its own depth written pass</summary>
    private uint mVao, mVbo;
    private int mVertexCount;
    private uint mTransVao, mTransVbo;
    private int mTransVertexCount;
    private uint mLavaVao, mLavaVbo;

    private int mLavaVertexCount;

    private bool mIsDirty = true;

    private bool mIsChunkModified = false;

    private bool mIsGpuInitialized;
    private bool mIsTransGpuInitialized;
    private bool mIsLavaGpuInitialized;

    public bool IsLoaded { get; set; }

    /// <summary>Whether the player ever changed this chunk, so it lives on disk instead of regenerating; stays set after a save</summary>
    public bool HasChunkBeenModified
    {
        get => mIsChunkModified;
        set
        {
            mIsChunkModified = value;
            if (value)
                NeedsSave = true;
        }
    }

    public bool NeedsSave { get; set; }

    /// <summary>Read from a save file: modified, but the file already matches, so no write is needed</summary>
    public void MarkLoadedFromSave() => mIsChunkModified = true;

    [ThreadStatic] private static List<ChunkVertex>? sVertexBuffer;
    [ThreadStatic] private static List<ChunkVertex>? sTransVertexBuffer;
    [ThreadStatic] private static List<ChunkVertex>? sLavaVertexBuffer;

    public readonly byte[] Biomes = new byte[WIDTH * DEPTH];
    public readonly Vector3[] GrassTint = new Vector3[WIDTH * DEPTH];
    public readonly Vector3[] FoliageTint = new Vector3[WIDTH * DEPTH];
    public readonly Vector3[] TuftTint = new Vector3[WIDTH * DEPTH];

    public Chunk(int chunkX, int chunkZ, World world)
    {
        ChunkX = chunkX;
        ChunkZ = chunkZ;
        mWorld = world;
        mBlocks = new byte[VOLUME];
        mSkyLightLevels = new byte[VOLUME / 2];
        mBlockLightR = new byte[VOLUME / 2];
        mBlockLightG = new byte[VOLUME / 2];
        mBlockLightB = new byte[VOLUME / 2];
        mMetadata = new byte[VOLUME / 2];

        IsLoaded = false;
    }

    public Chunk SnapshotForSave()
    {
        var copy = new Chunk(ChunkX, ChunkZ, mWorld);
        Array.Copy(mBlocks, copy.mBlocks, mBlocks.Length);
        Array.Copy(mMetadata, copy.mMetadata, mMetadata.Length);
        return copy;
    }

    /// <summary>Flat index x + z*WIDTH + y*WIDTH*DEPTH, so each Y layer is contiguous</summary>
    private static int GetIndex(int x, int y, int z) => x + z * WIDTH + y * WIDTH * DEPTH;

    private static bool InRange(int x, int y, int z) =>
        x >= 0 && x < WIDTH && y >= 0 && y < HEIGHT && z >= 0 && z < DEPTH;

    public BlockType GetBlock(int x, int y, int z)
    {
        if (x < 0 || x >= WIDTH || y < 0 || y >= HEIGHT || z < 0 || z >= DEPTH)
            return BlockType.Air;

        return (BlockType)mBlocks[GetIndex(x, y, z)];
    }

    /// <summary>Even indices use the low nibble, odd indices the high nibble of the shared byte</summary>
    public int GetSkyLight(int x, int y, int z)
    {
        if (x < 0 || x >= WIDTH || y < 0 || y >= HEIGHT || z < 0 || z >= DEPTH)
            return MAX_LIGHT;

        int index = GetIndex(x, y, z);
        int byteIndex = index / 2;
        return (index & 1) == 0 ? mSkyLightLevels[byteIndex] & 0x0F : (mSkyLightLevels[byteIndex] >> 4) & 0x0F;
    }

    public void SetSkyLightDirect(int x, int y, int z, byte level)
    {
        if (x < 0 || x >= WIDTH || y < 0 || y >= HEIGHT || z < 0 || z >= DEPTH)
            return;

        int index = GetIndex(x, y, z);
        int byteIndex = index / 2;

        if ((index & 1) == 0)
            mSkyLightLevels[byteIndex] = (byte)((mSkyLightLevels[byteIndex] & 0xF0) | (level & 0x0F));
        else
            mSkyLightLevels[byteIndex] = (byte)((mSkyLightLevels[byteIndex] & 0x0F) | ((level & 0x0F) << 4));
    }

    public int GetBlockLight(int x, int y, int z) =>
        Math.Max(GetBlockLightR(x, y, z), Math.Max(GetBlockLightG(x, y, z), GetBlockLightB(x, y, z)));

    public void SetBlockLightDirect(int x, int y, int z, byte r, byte g, byte b)
    {
        if (!InRange(x, y, z))
            return;

        int index = GetIndex(x, y, z);
        WriteNibble(mBlockLightR, index, r);
        WriteNibble(mBlockLightG, index, g);
        WriteNibble(mBlockLightB, index, b);
    }

    public void SetBlockLightChannelDirect(int x, int y, int z, int channel, byte level)
    {
        if (!InRange(x, y, z))
            return;

        int index = GetIndex(x, y, z);
        switch (channel)
        {
            case 0: WriteNibble(mBlockLightR, index, level); break;
            case 1: WriteNibble(mBlockLightG, index, level); break;
            default: WriteNibble(mBlockLightB, index, level); break;
        }
    }


    public int GetMetadata(int x, int y, int z)
    {
        if (x < 0 || x >= WIDTH || y < 0 || y >= HEIGHT || z < 0 || z >= DEPTH)
            return 0;

        int index = GetIndex(x, y, z);
        int byteIndex = index / 2;

        return (index & 1) == 0 ? mMetadata[byteIndex] & 0x0F : (mMetadata[byteIndex] >> 4) & 0x0F;
    }

    public void SetMetadata(int x, int y, int z, byte value)
    {
        if (x < 0 || x >= WIDTH || y < 0 || y >= HEIGHT || z < 0 || z >= DEPTH)
            return;

        int index = GetIndex(x, y, z);
        int byteIndex = index / 2;

        if ((index & 1) == 0)
            mMetadata[byteIndex] = (byte)((mMetadata[byteIndex] & 0xF0) | (value & 0x0F));
        else
            mMetadata[byteIndex] = (byte)((mMetadata[byteIndex] & 0x0F) | ((value & 0x0F) << 4));
        MarkDirty();
    }

    /// <summary>Also clears metadata; unlike World.SetBlock there is no lighting or hooks</summary>
    public void SetBlock(int x, int y, int z, BlockType type)
    {
        if (x < 0 || x >= WIDTH || y < 0 || y >= HEIGHT || z < 0 || z >= DEPTH)
            return;

        int index = GetIndex(x, y, z);
        TrackSpongeChange((BlockType)mBlocks[index], type);
        mBlocks[index] = (byte)type;

        int byteIndex = index / 2;
        if ((index & 1) == 0)
            mMetadata[byteIndex] = (byte)(mMetadata[byteIndex] & 0xF0);
        else
            mMetadata[byteIndex] = (byte)(mMetadata[byteIndex] & 0x0F);

        MarkDirty();
    }

    public void MarkDirty()
    {
        if (!mIsDirty)
        {
            mIsDirty = true;
            mWorld.NotifyDirty(this);
        }
    }

    public void RebuildMeshIfDirty()
    {
        if (!mIsDirty)
            return;

        mIsDirty = false;

        // Headless host has no mesh to rebuild; flag is already cleared so it won't backlog
        if (!RenderBackend.HasGpu)
            return;

        var vertices = sVertexBuffer ??= new List<ChunkVertex>(1 << 14);
        var transVertices = sTransVertexBuffer ??= new List<ChunkVertex>(1 << 10);
        var lavaVertices = sLavaVertexBuffer ??= new List<ChunkVertex>(1 << 8);
        vertices.Clear();
        transVertices.Clear();
        lavaVertices.Clear();

        for (int x = 0; x < WIDTH; x++)
        {
            for (int y = 0; y < HEIGHT; y++)
            {
                for (int z = 0; z < DEPTH; z++)
                {
                    BlockType block = (BlockType)mBlocks[GetIndex(x, y, z)];
                    if (block == BlockType.Air)
                        continue;

                    if (SuppressedCells.HasAny && SuppressedCells.Contains(ChunkX * WIDTH + x, y, ChunkZ * DEPTH + z))
                        continue;

                    BuildCell(vertices, transVertices, lavaVertices, x, y, z, block);
                }
            }
        }

        mVertexCount = vertices.Count;
        UploadToGpu(vertices, ref mVao, ref mVbo, ref mIsGpuInitialized);

        mTransVertexCount = transVertices.Count;
        UploadToGpu(transVertices, ref mTransVao, ref mTransVbo, ref mIsTransGpuInitialized);

        mLavaVertexCount = lavaVertices.Count;
        UploadToGpu(lavaVertices, ref mLavaVao, ref mLavaVbo, ref mIsLavaGpuInitialized);

        // Don't let one huge chunk pin a giant buffer forever
        if (vertices.Capacity > 1 << 20) sVertexBuffer = null;
    }

    private bool mRenderAllFaces;

    internal void BuildMovingCell(Vector3i p, List<ChunkVertex> verts)
    {
        int x = p.X - ChunkX * WIDTH, z = p.Z - ChunkZ * DEPTH;
        var block = GetBlock(x, p.Y, z);
        if (block == BlockType.Air)
            return;

        mRenderAllFaces = true;
        try
        {
            BuildCell(verts, new List<ChunkVertex>(), new List<ChunkVertex>(), x, p.Y, z, block);
        }
        finally
        {
            mRenderAllFaces = false;
        }
    }

    internal void BuildMovingPistonHead(Vector3i p, int headMeta, bool shortRod, List<ChunkVertex> verts)
    {
        int x = p.X - ChunkX * WIDTH, z = p.Z - ChunkZ * DEPTH;
        BuildPistonHeadFaces(verts, x, p.Y, z, p.X, p.Z, headMeta, shortRod, BrightestOpenCell(x, p.Y, z));
    }

    private (int x, int y, int z) BrightestOpenCell(int x, int y, int z) =>
        BlockRegistry.IsTransparent(GetBlockAt(x, y, z)) ? (x, y, z) : BrightestOpenNeighbour(x, y, z);

    /// <summary>A sliding block's cell already holds the arriving solid block (light 0), so borrow a neighbour's light</summary>
    private void RedirectLightFromSuppressed(ref int x, ref int y, ref int z)
    {
        if (!SuppressedCells.Contains(ChunkX * WIDTH + x, y, ChunkZ * DEPTH + z))
            return;

        (x, y, z) = BrightestOpenNeighbour(x, y, z);
    }

    private (int x, int y, int z) BrightestOpenNeighbour(int x, int y, int z)
    {
        var best = (x, y, z);
        int bestLight = -1;
        foreach (var (_, dx, dy, dz) in FaceDirections)
        {
            int nx = x + dx, ny = y + dy, nz = z + dz;
            if (ny < 0 || ny >= HEIGHT || !BlockRegistry.IsTransparent(GetBlockAt(nx, ny, nz)) ||
                SuppressedCells.Contains(ChunkX * WIDTH + nx, ny, ChunkZ * DEPTH + nz))
                continue;

            var (r, g, b) = GetBlockLightRgbAt(nx, ny, nz);
            int light = Math.Max(GetSkyLightAt(nx, ny, nz), Math.Max(r, Math.Max(g, b)));
            if (light > bestLight)
            {
                bestLight = light;
                best = (nx, ny, nz);
            }
        }

        return best;
    }

    /// <summary>The body of RebuildMeshIfDirty for one cell, shared with BuildMovingCell</summary>
    private void BuildCell(List<ChunkVertex> vertices, List<ChunkVertex> transVertices, List<ChunkVertex> lavaVertices, int x, int y, int z,
        BlockType block)
    {
        float wx = ChunkX * WIDTH + x;
        float wz = ChunkZ * DEPTH + z;

        switch (BlockRegistry.Get(block).MeshShape)
        {
            case MeshShape.Cube: BuildBlockFaces(vertices, x, y, z, wx, wz, block); break;
            case MeshShape.Cross: BuildCrossFaces(vertices, x, y, z, wx, wz, block); break;
            case MeshShape.Torch: BuildTorchFaces(vertices, x, y, z, wx, wz, block); break;
            case MeshShape.Slab: BuildSlabFaces(vertices, x, y, z, wx, wz, block); break;
            case MeshShape.Stair: BuildStairFaces(vertices, x, y, z, wx, wz, block, GetMetadata(x, y, z)); break;
            case MeshShape.Fire: BuildFireFaces(transVertices, x, y, z, wx, wz, block); break;
            case MeshShape.Fluid:
                BuildFluidFaces(block == BlockType.Lava ? lavaVertices : transVertices, x, y, z, wx, wz, block);
                break;
            case MeshShape.Ice: BuildIceFaces(transVertices, x, y, z, wx, wz); break;
            case MeshShape.Facing: BuildFacingBlockFaces(vertices, x, y, z, wx, wz, block); break;
            case MeshShape.DoubleChest: BuildDoubleChestFaces(vertices, x, y, z, wx, wz); break;
            case MeshShape.Farmland: BuildFarmlandFaces(vertices, x, y, z, wx, wz); break;
            case MeshShape.Door: BuildDoorFaces(vertices, x, y, z, wx, wz, block); break;
            case MeshShape.Repeater: BuildRepeaterFaces(vertices, x, y, z, wx, wz, block); break;
            case MeshShape.SixWay: BuildSixWayFaces(vertices, x, y, z, wx, wz, block); break;
            case MeshShape.Piston: BuildPistonFaces(vertices, x, y, z, wx, wz, block); break;
            case MeshShape.PistonHead: BuildPistonHeadFaces(vertices, x, y, z, wx, wz); break;
            case MeshShape.Cactus: BuildCactusFaces(vertices, x, y, z, wx, wz); break;
            case MeshShape.Portal: BuildPortalFaces(transVertices, x, y, z, wx, wz); break;
            case MeshShape.Wire: BuildWireFaces(vertices, x, y, z, wx, wz); break;
            case MeshShape.Lever: BuildLeverFaces(vertices, x, y, z, wx, wz, block); break;
            case MeshShape.Button: BuildButtonFaces(vertices, x, y, z, wx, wz); break;
            case MeshShape.Cake: BuildCakeFaces(vertices, x, y, z, wx, wz); break;
            case MeshShape.Fence: BuildFenceFaces(vertices, x, y, z, wx, wz); break;
            case MeshShape.Rail: BuildRailFaces(vertices, x, y, z, wx, wz, block); break;
            case MeshShape.Ladder:
                ChunkMeshBuilder.AddLadder(vertices, wx, y, wz, BlockLadder.Facing(GetMetadata(x, y, z)), LightAt(x, y, z));
                break;
            case MeshShape.Trapdoor:
                ChunkMeshBuilder.AddTrapdoor(vertices, wx, y, wz, GetMetadata(x, y, z), LightAt(x, y, z));
                break;
            case MeshShape.Bed:
                ChunkMeshBuilder.AddBed(vertices, wx, y, wz, GetMetadata(x, y, z), LightAt(x, y, z));
                break;
            case MeshShape.Plate: BuildPlateFaces(vertices, x, y, z, wx, wz, block); break;
        }
    }

    private int GetSkyLightAt(int x, int y, int z)
    {
        if (y >= HEIGHT)
            return MAX_LIGHT;

        if (y < 0)
            return 0;

        if (SuppressedCells.HasAny)
        {
            RedirectLightFromSuppressed(ref x, ref y, ref z);
        }

        if (x >= 0 && x < WIDTH && z >= 0 && z < DEPTH)
            return GetSkyLight(x, y, z);

        int worldX = ChunkX * WIDTH + x;
        int worldZ = ChunkZ * DEPTH + z;

        return mWorld.GetSkyLight(worldX, y, worldZ);
    }

    private int GetBlockLightAt(int x, int y, int z)
    {
        if (y >= HEIGHT || y < 0)
            return 0;

        if (SuppressedCells.HasAny)
        {
            RedirectLightFromSuppressed(ref x, ref y, ref z);
        }

        if (x >= 0 && x < WIDTH && z >= 0 && z < DEPTH)
            return GetBlockLight(x, y, z);

        int worldX = ChunkX * WIDTH + x;
        int worldZ = ChunkZ * DEPTH + z;

        return mWorld.GetBlockLight(worldX, y, worldZ);
    }

    private (int r, int g, int b) GetBlockLightRgbAt(int x, int y, int z)
    {
        if (y >= HEIGHT || y < 0)
            return (0, 0, 0);

        if (SuppressedCells.HasAny)
        {
            RedirectLightFromSuppressed(ref x, ref y, ref z);
        }

        if (x >= 0 && x < WIDTH && z >= 0 && z < DEPTH)
            return (GetBlockLightR(x, y, z), GetBlockLightG(x, y, z), GetBlockLightB(x, y, z));

        int worldX = ChunkX * WIDTH + x;
        int worldZ = ChunkZ * DEPTH + z;

        return (mWorld.GetBlockLightR(worldX, y, worldZ), mWorld.GetBlockLightG(worldX, y, worldZ),
            mWorld.GetBlockLightB(worldX, y, worldZ));
    }

    private FaceLight LightAt(int x, int y, int z)
    {
        var (r, g, b) = GetBlockLightRgbAt(x, y, z);
        return FaceLight.Of(GetSkyLightAt(x, y, z), r, g, b);
    }

    private FaceLight LightAt((int x, int y, int z) cell) => LightAt(cell.x, cell.y, cell.z);

    private BlockType GetBlockAt(int x, int y, int z)
    {
        if (y < 0 || y >= HEIGHT)
            return BlockType.Air;

        if (x >= 0 && x < WIDTH && z >= 0 && z < DEPTH)
            return (BlockType)mBlocks[GetIndex(x, y, z)];

        int worldX = ChunkX * WIDTH + x;
        int worldZ = ChunkZ * DEPTH + z;
        return mWorld.GetBlock(worldX, y, worldZ);
    }

    /// <summary>Cached sponge count so fluid code can skip its sponge scan; kept by SetBlock and SetBlockGenerating</summary>
    internal int SpongeCount { get; private set; }

    private void TrackSpongeChange(BlockType oldType, BlockType newType)
    {
        if (oldType == newType)
            return;

        if (oldType == BlockType.Sponge)
            SpongeCount--;

        if (newType == BlockType.Sponge)
            SpongeCount++;
    }

    private int GetMetadataAt(int x, int y, int z)
    {
        if (y < 0 || y >= HEIGHT)
            return 0;

        if (x >= 0 && x < WIDTH && z >= 0 && z < DEPTH)
            return GetMetadata(x, y, z);

        return mWorld.GetMetadata(ChunkX * WIDTH + x, y, ChunkZ * DEPTH + z);
    }

    private bool IsTransparent(int x, int y, int z)
    {
        if (y < 0 || y >= HEIGHT)
            return true;

        if (mRenderAllFaces)
            return true;

        if (SuppressedCells.HasAny && SuppressedCells.Contains(ChunkX * WIDTH + x, y, ChunkZ * DEPTH + z))
            return true;

        return BlockRegistry.IsTransparent(GetBlockAt(x, y, z));
    }

    private void UploadToGpu(List<ChunkVertex> vertices, ref uint vao, ref uint vbo, ref bool initialized)
        => RenderBackend.Current.UploadChunkMesh(ref vao, ref vbo, ref initialized, vertices);

    public void Render()
    {
        if (mVertexCount == 0)
            return;

        RenderBackend.Current.DrawChunkMesh(mVao, mVertexCount);
    }

    public void RenderTransparent()
    {
        if (mTransVertexCount == 0)
            return;

        RenderBackend.Current.DrawChunkMesh(mTransVao, mTransVertexCount);
    }

    public void RenderLava()
    {
        if (mLavaVertexCount == 0)
            return;

        RenderBackend.Current.DrawChunkMesh(mLavaVao, mLavaVertexCount);
    }

    private static int ReadNibble(byte[] arr, int index) =>
        (index & 1) == 0 ? arr[index / 2] & 0x0F : (arr[index / 2] >> 4) & 0x0F;

    private static void WriteNibble(byte[] arr, int index, byte level)
    {
        int byteIndex = index / 2;
        if ((index & 1) == 0)
            arr[byteIndex] = (byte)((arr[byteIndex] & 0xF0) | (level & 0x0F));
        else
            arr[byteIndex] = (byte)((arr[byteIndex] & 0x0F) | ((level & 0x0F) << 4));
    }

    public int GetBlockLightR(int x, int y, int z) =>
        InRange(x, y, z) ? ReadNibble(mBlockLightR, GetIndex(x, y, z)) : 0;

    public int GetBlockLightG(int x, int y, int z) =>
        InRange(x, y, z) ? ReadNibble(mBlockLightG, GetIndex(x, y, z)) : 0;

    public int GetBlockLightB(int x, int y, int z) =>
        InRange(x, y, z) ? ReadNibble(mBlockLightB, GetIndex(x, y, z)) : 0;

    private void BuildPortalFaces(List<ChunkVertex> verts, int x, int y, int z, float wx, float wz)
    {
        bool alongX = GetBlockAt(x - 1, y, z) == BlockType.NetherPortal || GetBlockAt(x + 1, y, z) == BlockType.NetherPortal;
        var tex = BlockRegistry.GetTopTexture(BlockType.NetherPortal);
        var light = LightAt(x, y, z);

        if (alongX)
        {
            ChunkMeshBuilder.AddFaceBox(verts, wx, y, wz + 0.375f, wx + 1, y + 1, wz + 0.625f, Face.Front, tex, light);
            ChunkMeshBuilder.AddFaceBox(verts, wx, y, wz + 0.375f, wx + 1, y + 1, wz + 0.625f, Face.Back, tex, light);
        }
        else
        {
            ChunkMeshBuilder.AddFaceBox(verts, wx + 0.375f, y, wz, wx + 0.625f, y + 1, wz + 1, Face.Right, tex, light);
            ChunkMeshBuilder.AddFaceBox(verts, wx + 0.375f, y, wz, wx + 0.625f, y + 1, wz + 1, Face.Left, tex, light);
        }
    }
    
    public void Dispose()
    {
        if (mIsGpuInitialized)
        {
            RenderBackend.Current.DeleteChunkMesh(mVao, mVbo);
        }

        if (mIsTransGpuInitialized)
        {
            RenderBackend.Current.DeleteChunkMesh(mTransVao, mTransVbo);
        }

        if (mIsLavaGpuInitialized)
        {
            RenderBackend.Current.DeleteChunkMesh(mLavaVao, mLavaVbo);
        }
    }
}