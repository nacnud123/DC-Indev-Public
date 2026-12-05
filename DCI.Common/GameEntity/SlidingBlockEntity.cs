using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks.Voltite;
using DCI.Terrain.Voltite;

namespace DCI.GameEntity;

/// <summary>Client only visual of a block or piston arm sliding one cell; drawn by GameRenderer.RenderMovingBlocks.</summary>
public class SlidingBlockEntity : Entity
{
    private const int TICKS = 4;

    private readonly World mWorld;
    private readonly Vector3i mFrom, mTo;
    private int mAge;
    private bool mIsReleased;

    /// <summary>Hidden from the chunk mesher while this stands in for it (the destination of a pushed block, an extending arm's head cell)</summary>
    private readonly bool mHidesDestination;

    private readonly bool mIsArm;
    private readonly Vector3i mHeadCell;
    private readonly int mHeadMeta;
    private readonly Vector3i? mHeldBase;

    private struct MeshBuffer
    {
        public uint Vao, Vbo;
        public bool IsInitialized, IsBuilt;
        public int Count;
    }

    private MeshBuffer mMesh, mShortRodMesh;
    private (BlockType type, int meta) mBuiltFrom = (BlockType.Air, -1);

    public override bool IsTargetable => false;
    public override float ShadowSize => 0f;

    public static SlidingBlockEntity Arm(World world, Vector3i basePos, int facing, bool sticky, bool extending)
    {
        var headCell = Facing6.Offset(basePos, facing);
        int headMeta = facing | (sticky ? BlockPistonHead.STICKY_BIT : 0);

        return extending
            ? new SlidingBlockEntity(world, basePos, headCell, hide: true, isArm: true, headCell, headMeta, heldBase: null)
            : new SlidingBlockEntity(world, headCell, basePos, hide: false, isArm: true, headCell, headMeta, heldBase: basePos);
    }

    public SlidingBlockEntity(World world, Vector3i from, Vector3i to)
        : this(world, from, to, hide: true, isArm: false, default, 0, heldBase: null)
    {
    }

    private SlidingBlockEntity(World world, Vector3i from, Vector3i to, bool hide, bool isArm, Vector3i headCell,
        int headMeta, Vector3i? heldBase)
    {
        mWorld = world;
        mFrom = from;
        mTo = to;
        mHidesDestination = hide;
        mIsArm = isArm;
        mHeadCell = headCell;
        mHeadMeta = headMeta;
        mHeldBase = heldBase;

        // Tiny and centred, so pressure plates nearby don't count it
        Position = new Vector3(to.X + .5f, to.Y + .45f, to.Z + .5f);
        Width = .1f;
        Height = .1f;

        if (hide)
        {
            SuppressedCells.Add(world, to);
        }
        if (heldBase is { } b)
        {
            SuppressedCells.HoldExtended(world, b);
        }
    }

    /// <summary>One tick longer than the slide: see TryGetMesh</summary>
    public override void Tick(World world)
    {
        if (++mAge <= TICKS)
            return;

        IsAlive = false;
        Release();
    }

    /// <summary>Also called from Dispose, so unloading mid slide can't leave cells hidden</summary>
    private void Release()
    {
        if (mIsReleased)
            return;

        mIsReleased = true;
        if (mHidesDestination)
        {
            SuppressedCells.Remove(mWorld, mTo);
        }
        if (mHeldBase is { } b)
        {
            SuppressedCells.ReleaseExtended(mWorld, b);
        }
    }

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
    }

    /// <summary>The chunk format mesh to draw this frame and its translation (world shader, model).</summary>
    public bool TryGetMesh(out uint vao, out int vertexCount, out Vector3 offset)
    {
        vao = 0;
        vertexCount = 0;
        offset = Vector3.Zero;

        if (!IsAlive)
            return false;

        // Hold at the start until the next tick, since the slide spawns part way through one
        float t = Math.Clamp((mAge - 1 + PartialTick) / TICKS, 0f, 1f);
        var at = Vector3.Lerp(mFrom.ToVector3(), mTo.ToVector3(), t);

        var cell = mIsArm ? mHeadCell : mTo;
        var chunk = mWorld.GetChunk(cell.X >> 4, cell.Z >> 4);
        if (chunk == null)
            return false;

        if (mIsArm)
        {
            bool shortRod = Vector3.Distance(at, mHeadCell.ToVector3()) > 0.5f;
            ref var mesh = ref shortRod ? ref mShortRodMesh : ref mMesh;
            if (!mesh.IsBuilt)
            {
                var verts = new List<ChunkVertex>();
                chunk.BuildMovingPistonHead(mHeadCell, mHeadMeta, shortRod, verts);
                Upload(ref mesh, verts);
            }

            vao = mesh.Vao;
            vertexCount = mesh.Count;
            offset = at - mHeadCell.ToVector3();
            return vertexCount > 0;
        }

        var type = mWorld.GetBlock(mTo.X, mTo.Y, mTo.Z);
        if (type == BlockType.Air)
            return false;

        // Rebuilt if the block under it changes, since the effect can arrive just before the block
        int meta = mWorld.GetMetadata(mTo.X, mTo.Y, mTo.Z);
        if (!mMesh.IsBuilt || mBuiltFrom != (type, meta))
        {
            var verts = new List<ChunkVertex>();
            chunk.BuildMovingCell(mTo, verts);
            Upload(ref mMesh, verts);
            mBuiltFrom = (type, meta);
        }

        vao = mMesh.Vao;
        vertexCount = mMesh.Count;
        offset = at - mTo.ToVector3();
        return vertexCount > 0;
    }

    private static void Upload(ref MeshBuffer mesh, List<ChunkVertex> verts)
    {
        RenderBackend.Current.UploadChunkMesh(ref mesh.Vao, ref mesh.Vbo, ref mesh.IsInitialized, verts);
        mesh.Count = verts.Count;
        mesh.IsBuilt = true;
    }

    public override void Dispose()
    {
        if (mMesh.IsInitialized)
        {
            RenderBackend.Current.DeleteChunkMesh(mMesh.Vao, mMesh.Vbo);
        }
        if (mShortRodMesh.IsInitialized)
        {
            RenderBackend.Current.DeleteChunkMesh(mShortRodMesh.Vao, mShortRodMesh.Vbo);
        }

        Release();
    }
}
