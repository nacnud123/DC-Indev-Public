using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

/// <summary>Base class for all block types; one shared instance per type (see BlockRegistry), not per placed block</summary>
public abstract class Block
{
    private static readonly TextureCoords KDefaultCoords = UvHelper.FromTileCoords(0, 0);

    public abstract BlockType Type { get; }
    public virtual RenderingType RenderType => RenderingType.Normal;

    public virtual MeshShape MeshShape => RenderType switch
    {
        RenderingType.Cross => MeshShape.Cross,
        RenderingType.Torch => MeshShape.Torch,
        RenderingType.Slab => MeshShape.Slab,
        RenderingType.Stair => MeshShape.Stair,
        RenderingType.Fire => MeshShape.Fire,
        RenderingType.Flat => MeshShape.None,
        _ => MeshShape.Cube
    };
    public virtual BlockBreakMaterial BreakMaterial => BlockBreakMaterial.None;
    public abstract string Name { get; }
    public virtual string GetName(byte metadata) => Name;
    public virtual bool IsSolid => true;
    public virtual bool HasGravity => false;
    public virtual bool IsBreakable => true;
    public virtual bool IsReplaceable => false;
    public virtual bool ShowInInventory => true;

    public virtual bool BlocksLight => LightOpacity >= 15;
    public virtual bool IsTransparent => !BlocksLight;

    public virtual bool SuffocatesBeneath => false;
    public virtual bool NeedsSupportBelow => false;

    public virtual bool HasCrossOffset => true;

    public virtual int LightEmission => 0;
    public virtual int LightOpacity => 15;
    public virtual float Hardness => 1.0f;

    /// <summary>How much a blast weakens passing through this block; stone shrugs off more than its hardness suggests, fluids smother it</summary>
    public virtual float BlastResistance =>
        !IsBreakable || Hardness < 0f ? float.PositiveInfinity
        : IsFluid ? 100f
        : BreakMaterial == BlockBreakMaterial.Stone ? Hardness * 4f
        : Hardness;
    public virtual bool TicksRandomly => false;
    public virtual bool IsFlamable => false;

    public virtual int RandomTickDivisor => 1;

    public virtual bool IsFluid => false;
    public virtual bool SlowsEntities => false;

    public virtual float Slipperiness => 0.6f;
    public virtual float WalkSpeedMultiplier => 1f;

    public virtual List<BlockType> BlocksThatCanSupport => new List<BlockType>() { BlockType.All };

    public virtual Vector3 BoundsMin => Vector3.Zero;
    public virtual Vector3 BoundsMax => Vector3.One;

    public virtual (Vector3 Min, Vector3 Max) GetBounds(World world, int x, int y, int z) => (BoundsMin, BoundsMax);

    public virtual void AddCollisionBoxes(World world, int x, int y, int z, List<Aabb> into)
    {
        if (!IsSolid)
            return;

        var at = new Vector3(x, y, z);
        if (RenderType == RenderingType.Stair)
        {
            into.Add(new Aabb(at, at + new Vector3(1f, 0.5f, 1f)));
            var (min, max) = world.GetMetadata(x, y, z) switch
            {
                0 => (new Vector3(0f, 0.5f, 0f), new Vector3(1f, 1f, 0.5f)),
                1 => (new Vector3(0f, 0.5f, 0.5f), new Vector3(1f, 1f, 1f)),
                2 => (new Vector3(0.5f, 0.5f, 0f), new Vector3(1f, 1f, 1f)),
                3 => (new Vector3(0f, 0.5f, 0f), new Vector3(0.5f, 1f, 1f)),
                _ => (new Vector3(0f, 0.5f, 0.5f), new Vector3(1f, 1f, 1f)),
            };
            into.Add(new Aabb(at + min, at + max));
            return;
        }

        var (bMin, bMax) = GetBounds(world, x, y, z);
        into.Add(new Aabb(at + bMin, at + bMax));
    }

    protected static (Vector3 Min, Vector3 Max) Box((float x0, float y0, float z0, float x1, float y1, float z1) b) =>
        (new Vector3(b.x0, b.y0, b.z0), new Vector3(b.x1, b.y1, b.z1));

    public virtual TextureCoords TopTextureCoords => KDefaultCoords;
    public virtual TextureCoords GetTopTexture(byte metadata) => TopTextureCoords;
    public virtual TextureCoords BottomTextureCoords => KDefaultCoords;
    public virtual TextureCoords FrontTextureCoords => SideTextureCoords;
    public virtual TextureCoords BackTextureCoords => SideTextureCoords;
    public virtual TextureCoords LeftTextureCoords => SideTextureCoords;
    public virtual TextureCoords RightTextureCoords => SideTextureCoords;
    public virtual TextureCoords SideTextureCoords => KDefaultCoords;
    public virtual TextureCoords GetSideTexture(byte metadata) => SideTextureCoords;
    public virtual TextureCoords? SideOverlayTextureCoords => null;

    public virtual TextureCoords SnowedSideTextureCoords => SideTextureCoords;

    public virtual TextureCoords InventoryTextureCoords => TopTextureCoords;

    public virtual bool UsesItemAtlas => false;

    /// <summary>Separate from InventoryTextureCoords: break particles always sample world.png even when UsesItemAtlas is set.</summary>
    public virtual TextureCoords ItemIconTextureCoords => InventoryTextureCoords;

    public virtual TextureCoords GetIconTexture(byte metadata) => ItemIconTextureCoords;

    public virtual int TickRate => 0;

    public virtual void RandomDisplayTick(World world, int x, int y, int z, Random random) { }
    public virtual void RandomTick(World world, int x, int y, int z, Random random) { }
    public virtual void ScheduledTick(World world, int x, int y, int z, Random random) { }
    public virtual void OnPlaced(World world, int x, int y, int z) { }
    public virtual void OnRemoved(World world, int x, int y, int z) { }

    /// <summary>Gets the metadata from before removal, which SetBlock has already cleared; defaults to the overload without it</summary>
    public virtual void OnRemoved(World world, int x, int y, int z, byte oldMetadata) => OnRemoved(world, x, y, z);
    public virtual void OnEntityWalking(World world, int x, int y, int z, Random random) { }
    public virtual void OnPunched(World world, int x, int y, int z) { }
    public virtual bool OnRightClick(World world, int x, int y, int z) => false;

    public virtual bool CanBlockSupport(BlockType beneath)
    {
        var needed = BlocksThatCanSupport;
        if (needed.Contains(BlockType.All))
            return true;

        return needed.Contains(beneath);
    }

    public virtual ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(this.Type, metadata: ItemMetadata(metadata));

    /// <summary>True when metadata is the item variant (wool colour, wood species) rather than placement state like facing.</summary>
    public virtual bool KeepsMetadataAsItem => false;

    public virtual byte ItemMetadata(byte metadata) => KeepsMetadataAsItem ? metadata : (byte)0;
    public virtual ItemStack? GetDrop(byte metadata, Item? tool) => GetDrop(metadata);
    public virtual ToolType PreferredTool => ToolType.None;
    public virtual ToolTier MinimumTier => ToolTier.None;

    public bool CanHarvestWith(Item? tool) =>
        MinimumTier == ToolTier.None
        || (tool != null && tool.ToolType == PreferredTool && HarvestLevel(tool.ToolTier) >= HarvestLevel(MinimumTier));

    private static int HarvestLevel(ToolTier tier) => tier switch
    {
        ToolTier.Wood or ToolTier.Gold => 0,
        ToolTier.Stone => 1,
        ToolTier.Iron => 2,
        ToolTier.Diamond => 3,
        _ => -1,
    };
    public virtual int DropCount => 1;
    public virtual int MaxStackSize => 64;

    public virtual Vector3 LightEmissionColor => Vector3.One;

    public virtual void OnEntityInside(World world, int x, int y, int z, Entity entity)
    {
    }

    public virtual void OnEntityCollided(World world, int x, int y, int z, Entity entity)
    {
    }
}
