using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain.Voltite;

namespace DCI.Terrain.Blocks.Voltite;

public class BlockPressurePlate : Block
{
    public override MeshShape MeshShape => MeshShape.Plate;

    private readonly BlockType mType;
    private readonly string mName;
    private readonly BlockType mLooksLike;
    private readonly bool mTriggersOnAnyEntity;

    public BlockPressurePlate(BlockType type, string name, BlockType looksLike, bool anyEntity)
    {
        mType = type;
        mName = name;
        mLooksLike = looksLike;
        mTriggersOnAnyEntity = anyEntity;
    }

    public override BlockType Type => mType;
    public override string Name => mName;
    public override RenderingType RenderType => RenderingType.Flat;
    public override bool IsSolid => false;
    public override bool NeedsSupportBelow => true;
    public override float Hardness => .5f;
    public override int LightOpacity => 0;
    public override bool IsTransparent => true;

    public override BlockBreakMaterial BreakMaterial =>
        mTriggersOnAnyEntity ? BlockBreakMaterial.Wooden : BlockBreakMaterial.Stone;

    public override ToolType PreferredTool => mTriggersOnAnyEntity ? ToolType.Axe : ToolType.Pickaxe;
    public override ToolTier MinimumTier => mTriggersOnAnyEntity ? ToolTier.None : ToolTier.Wood;
    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(mType);
    
    public override TextureCoords SideTextureCoords => BlockRegistry.GetSideTexture(mLooksLike);
    public override TextureCoords TopTextureCoords => BlockRegistry.GetTopTexture(mLooksLike);
    public override TextureCoords InventoryTextureCoords => BlockRegistry.GetTopTexture(mLooksLike);

    public override Vector3 BoundsMin => new(1f / 16f, 0f, 1f / 16f);
    public override Vector3 BoundsMax => new(15f / 16f, 1f / 16f, 15f / 16);

    public override int TickRate => 10;

    public const int ON_BIT = 8;
    public static bool IsOn(int meta) => (meta & ON_BIT) != 0;
    
    public static (float x0, float y0, float z0, float x1, float y1, float z1) GetLocalBounds(int meta) =>
        (1f / 16f, 0f, 1f / 16f, 15f / 16f, IsOn(meta) ? 0.5f / 16f : 1f / 16f, 15f / 16f);

    private bool Qualifies(Entity e) => e.IsAlive &&
                                        (mTriggersOnAnyEntity || e is Player || e.IsPhysicallySolid ||
                                         e is not (DroppedItemEntity or ArrowEntity));

    public override void OnEntityInside(World world, int x, int y, int z, Entity entity)
    {
        // A connected client never runs the release tick, so a plate pressed here would stick; the server presses it
        if(world.ServerDrivenBlockTicks || !Qualifies(entity))
            return;

        int meta = world.GetMetadata(x, y, z);
        if(IsOn(meta))
            return;

        SetPressed(world, x, y, z, meta, pressed: true);
        world.ScheduleBlockTick(x, y, z);
    }

    public override void ScheduledTick(World world, int x, int y, int z, Random random)
    {
        int meta = world.GetMetadata(x, y, z);
        if(!IsOn(meta))
            return;

        if (AnyoneStanding(world, x, y, z))
        {
            world.ScheduleBlockTick(x, y, z);
        }
        else
        {
            SetPressed(world, x, y, z, meta, pressed: false);
        }
    }
    
    private bool AnyoneStanding(World world, int x, int y, int z)
    {
        var cell = new Aabb(new Vector3(x + 1f / 16f, y, z + 1f / 16f), new Vector3(x + 15f / 16f, y + 0.25f, z + 15f / 16f));

        foreach (var e in world.Entities)
        {
            if (Qualifies(e) && e.GetBoundingBox().Intersects(cell))
                return true;
        }

        foreach (var p in world.Players)
        {
            if (p.IsAlive && p.GetBoundingBox().Intersects(cell))
                return true;
        }

        return false;
    }
    
    private static void SetPressed(World world, int x, int y, int z, int meta, bool pressed)
    {
        world.SetMetadata(x, y, z, (byte)(pressed ? meta | ON_BIT : meta & ~ON_BIT));
        world.SetChunkAsModified(x, y, z);
        VoltiteEngine.NotifyNeighbors(world, x, y, z);
        
        GameContext.Current?.AudioManager?.PlayAudio("Resources/Audio/Click.ogg", GameContext.Current.AudioManager.SfxVol);
    }

}