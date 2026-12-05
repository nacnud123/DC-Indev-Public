using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.GameEntity;

/// <summary>A gravity block (sand, gravel) that lost its support: falls slowly and becomes a block again on landing.</summary>
public class FallingBlockEntity : Entity
{
    public override bool IsTargetable => false;
    public override float ShadowSize => 0.45f;

    private const float GRAVITY_PER_TICK = 0.04f;
    private const float DRAG = 0.98f;
    private const int MAX_FALL_TICKS = 100;

    private readonly BlockType mBlock;
    private readonly IRenderHandle? mAtlas;
    private IRenderHandle? mMesh;
    private int mVertexCount;
    private int mFallTicks;

    public FallingBlockEntity(Vector3 position, BlockType block)
    {
        mBlock = block;
        Position = position;

        // Just under a full block so it doesn't catch on a one block shaft's walls
        Width = 0.98f;
        Height = 0.98f;

        mAtlas = RenderBackend.Current.WorldAtlas;
        var arr = ItemMesh.Build(ItemStack.FromBlock(block));
        mVertexCount = arr.Length / ItemMesh.VERTEX_STRIDE;
        mMesh = RenderBackend.Current.CreateMesh(arr, mVertexCount);
    }

    public BlockType Block => mBlock;

    public static Action<FallingBlockEntity>? DefaultOnSpawned;

    public static void SpawnFrom(World world, Vector3i pos, Action<FallingBlockEntity>? onSpawned = null)
    {
        var type = world.GetBlock(pos.X, pos.Y, pos.Z);
        if (!BlockRegistry.IsGravityBlock(type))
            return;

        world.SetBlock(pos.X, pos.Y, pos.Z, BlockType.Air);
        world.SetChunkAsModified(pos.X, pos.Y, pos.Z);

        // Centred on the cell horizontally; Position is the feet, so Y is the cell's own floor
        var entity = new FallingBlockEntity(new Vector3(pos.X + 0.5f, pos.Y, pos.Z + 0.5f), type);
        (onSpawned ?? DefaultOnSpawned)?.Invoke(entity);
        world.AddEntity(entity);
    }

    public static void CollapseColumnAbove(World world, Vector3i pos, Action<FallingBlockEntity>? onSpawned = null)
    {
        int y = pos.Y + 1;
        while (BlockRegistry.IsGravityBlock(world.GetBlock(pos.X, y, pos.Z)))
        {
            SpawnFrom(world, new Vector3i(pos.X, y, pos.Z), onSpawned);
            y++;
        }
    }

    public override void Tick(World world)
    {
        const float dt = TickSystem.TICK_DURATION;

        // Per tick maths; Velocity stays in blocks per second
        Vector3 motion = Velocity * dt;
        motion.Y -= GRAVITY_PER_TICK;

        Vector3 actual = Physics.MoveWithCollision(world, GetBoundingBox(), motion);
        Position += actual;

        // Compared against the motion before drag, so a near exact landing still counts
        bool landed = MathF.Abs(actual.Y) < MathF.Abs(motion.Y) * 0.99f && motion.Y < 0f;

        motion *= DRAG;
        Velocity = motion / dt;

        if (!landed && ++mFallTicks < MAX_FALL_TICKS)
            return;

        IsAlive = false;

        // Land in the cell the entity's own centre now sits in, so it stacks on whatever stopped it
        int bx = (int)MathF.Floor(Position.X);
        int by = (int)MathF.Floor(Position.Y + 0.5f);
        int bz = (int)MathF.Floor(Position.Z);

        var occupying = world.GetBlock(bx, by, bz);
        bool canPlace = landed && (occupying == BlockType.Air || BlockRegistry.Get(occupying).IsReplaceable);

        if (canPlace)
        {
            world.SetBlock(bx, by, bz, mBlock);
            world.SetChunkAsModified(bx, by, bz);
            GameContext.Current.AudioManager.PlayBlockContactSound(BlockRegistry.GetBlockBreakMaterial(mBlock));
            return;
        }

        var drop = BlockRegistry.GetDrop(mBlock, 0);
        if (drop.HasValue)
        {
            world.AddEntity(new DroppedItemEntity(Position, drop.Value));
        }
    }

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        if (mMesh == null)
            return;

        // ItemMesh builds the cube in 0..1 local space; shift back by half a block to centre it on X/Z.
        Matrix4x4 mvp =
            Matrix4x4.CreateTranslation(-0.5f, 0f, -0.5f)
            * Matrix4x4.CreateTranslation(Position)
            * view
            * projection;

        RenderBackend.Current.DrawMesh(mMesh, mAtlas, mvp);
    }

    public override void Dispose()
    {
        mMesh?.Dispose();
        mMesh = null;
    }
}
