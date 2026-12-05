using DCI.Core;
using DCI.Items;
using DCI.Net;
using DCI.Rendering;
using DCI.Terrain.Voltite;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Interaction;

public class BlockDoor : Block
{
    public override MeshShape MeshShape => MeshShape.Door;

    public override (Vector3 Min, Vector3 Max) GetBounds(World world, int x, int y, int z)
    {
        var (x0, z0, x1, z1) = GetLocalBounds(ShapeMeta(world.GetMetadata(x, y, z), world.GetMetadata(x, y - 1, z)));
        return (new Vector3(x0, 0f, z0), new Vector3(x1, 1f, z1));
    }

    private readonly BlockType mType;
    private readonly string mName;
    private readonly bool mIsHandOpenable;
    
    public BlockDoor() : this(BlockType.WoodDoor, "Wooden Door", handOpenable: true) { }

    public BlockDoor(BlockType type, string name, bool handOpenable)
    {
        mType = type;
        mName = name;
        mIsHandOpenable = handOpenable;
    }
    
    
    public override BlockType Type => mType;
    public override string Name => mName;
    public override float Hardness => mIsHandOpenable ? 3f : 5f;
    public override BlockBreakMaterial BreakMaterial => mIsHandOpenable ? BlockBreakMaterial.Wooden : BlockBreakMaterial.Stone;
    public override ToolType PreferredTool => mIsHandOpenable ? ToolType.Axe : ToolType.Pickaxe;
    public override int MaxStackSize => 1;
    public override ToolTier MinimumTier => mIsHandOpenable ? ToolTier.None : ToolTier.Wood;
    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(mType);

    /// <summary>world.png: wood door in column 0, iron in column 1, bottom half on row 10 and top half directly above it on row 11; Items.png row 7 holds the wood then iron door icon</summary>
    private bool IsIron => mType == BlockType.IronDoor;

    public override TextureCoords InventoryTextureCoords => UvHelper.FromTileCoords(IsIron ? 1 : 0, 10);

    public override bool UsesItemAtlas => true;
    public override TextureCoords ItemIconTextureCoords => UvHelper.FromTileCoords(IsIron ? 5 : 4, 7);

    /// <summary>Bottom half: bits 0 and 1 facing, bit 2 open. Top half: bit 3 set, bit 2 the flipped hinge (see PlacementMeta).</summary>
    public const int OPEN_BIT = 4, TOP_BIT = 8, HINGE_BIT = 4;
    public static bool IsOpen(int meta) => (meta & OPEN_BIT) != 0;
    public static bool IsTopHalf(int meta) => (meta & TOP_BIT) != 0;

    /// <summary>The bottom half holds the shape for both halves, so the top is drawn and collided from it</summary>
    public static int ShapeMeta(int meta, int belowMeta) => IsTopHalf(meta) ? (belowMeta & 7) | TOP_BIT : meta;

    /// <summary>Whether the door actually stands open: a flipped hinge door stores its closed position with the open bit set</summary>
    private static bool LooksOpen(World world, int x, int bottomY, int z) =>
        IsOpen(world.GetMetadata(x, bottomY, z)) != ((world.GetMetadata(x, bottomY + 1, z) & HINGE_BIT) != 0);

    public const float THICKNESS = 3f / 16f;

    public static int GetState(int meta) => (meta & OPEN_BIT) == 0 ? (meta - 1) & 3 : meta & 3;

    private static (float x0, float z0, float x1, float z1) StateBounds(int state) => state switch
    {
        0 => (0f, 0f, 1f, THICKNESS),
        1 => (1f - THICKNESS, 0f, 1f, 1f),
        2 => (0f, 1f - THICKNESS, 1f, 1f),
        _ => (0f, 0f, THICKNESS, 1f),
    };

    public static (float x0, float z0, float x1, float z1) GetLocalBounds(int meta) => StateBounds(GetState(meta));

    public static bool MirrorNegativeFace(int meta)
    {
        int state = GetState(meta);
        int side = state is 0 or 2 ? 2 : 4;
        int i4 = state / 2 + ((side & 1) ^ state) + (meta & OPEN_BIT) / OPEN_BIT;
        return (i4 & 1) != 0;
    }

    /// <summary>Bottom half metadata for a door placed here; a flipped hinge is stored as already open.</summary>
    public static byte PlacementMeta(World world, int x, int y, int z, Vector3 look, BlockType door)
    {
        // Facing from the look direction: positive X is 0, positive Z 1, negative X 2, negative Z 3
        int facing = MathF.Abs(look.X) > MathF.Abs(look.Z)
            ? (look.X > 0 ? 0 : 2)
            : (look.Z > 0 ? 1 : 3);

        var (dx, dz) = facing switch
        {
            0 => (0, 1),
            1 => (-1, 0),
            2 => (0, -1),
            _ => (1, 0),
        };

        bool Solid(int cx, int cy, int cz) => VoltiteEngine.IsConductor(world, cx, cy, cz);
        bool Door(int cx, int cz) => world.GetBlock(cx, y, cz) == door || world.GetBlock(cx, y + 1, cz) == door;

        int solidMinus = (Solid(x - dx, y, z - dz) ? 1 : 0) + (Solid(x - dx, y + 1, z - dz) ? 1 : 0);
        int solidPlus = (Solid(x + dx, y, z + dz) ? 1 : 0) + (Solid(x + dx, y + 1, z + dz) ? 1 : 0);
        bool doorMinus = Door(x - dx, z - dz);
        bool doorPlus = Door(x + dx, z + dz);

        if ((doorMinus && !doorPlus) || solidPlus > solidMinus)
            facing = ((facing - 1) & 3) | OPEN_BIT;

        return (byte)facing;
    }

    public override Vector3 BoundsMax => new(1f, 1f, THICKNESS);
    public override bool IsSolid => true;
    public override int TickRate => 1;

    public override bool IsTransparent => true;
    public override int LightOpacity => 0;

    public override bool OnRightClick(World world, int x, int y, int z)
    {
        if (!mIsHandOpenable)
            return true;

        int bottomY = IsTopHalf(world.GetMetadata(x, y, z)) ? y - 1 : y;
        Toggle(world, x, bottomY, z);
        return true;
    }

    public override void OnRemoved(World world, int x, int y, int z, byte oldMetadata)
    {
        bool top = IsTopHalf(oldMetadata);
        int otherY = top ? y - 1 : y + 1;
        sLastPowered.Remove((x, top ? y - 1 : y, z));

        // Only this door's own other half, since a stacked door above or below is separate
        if (world.GetBlock(x, otherY, z) == mType && IsTopHalf(world.GetMetadata(x, otherY, z)) != top)
        {
            world.SetBlock(x, otherY, z, BlockType.Air);
        }
    }

    private static readonly Dictionary<(int, int, int), bool> sLastPowered = new();

    public override void ScheduledTick(World world, int x, int y, int z, Random random)
    {
        int meta = world.GetMetadata(x, y, z);

        // Top half only checks for its bottom half; the bottom reads power for both
        if (IsTopHalf(meta))
        {
            if (world.GetBlock(x, y - 1, z) != mType)
            {
                world.SetBlock(x, y, z, BlockType.Air);
            }
            else
            {
                world.ScheduleBlockTick(x, y - 1, z);
            }
            return;
        }

        if (world.GetBlock(x, y + 1, z) != mType || !VoltiteEngine.IsConductor(world, x, y - 1, z))
        {
            world.SetBlock(x, y, z, BlockType.Air);
            world.AddEntity(new GameEntity.DroppedItemEntity(new Vector3(x + .5f, y + .5f, z + .5f), ItemStack.FromBlock(mType)));
            return;
        }

        var key = (x, y, z);
        bool powered = VoltiteEngine.IsIndirectlyPowered(world, x, y, z) || VoltiteEngine.IsIndirectlyPowered(world, x, y + 1, z);
        bool lastPowered = sLastPowered.TryGetValue(key, out var lp) && lp;

        if (powered == lastPowered)
            return;

        sLastPowered[key] = powered;

        if (LooksOpen(world, x, y, z) != powered)
        {
            Toggle(world, x, y, z);
        }
    }

    /// <summary>Flips the open bit; only the bottom half stores it, so the top's hinge bit is left alone</summary>
    private static void Toggle(World world, int x, int bottomY, int z)
    {
        int meta = world.GetMetadata(x, bottomY, z) ^ OPEN_BIT;
        world.SetMetadata(x, bottomY, z, (byte)meta);
        world.SetChunkAsModified(x, bottomY, z);

        GameContext.Current.PlayEffect(EffectId.DoorToggle, new Vector3i(x, bottomY, z),
            LooksOpen(world, x, bottomY, z) ? 1 : 0);
        
        /*GameContext.Current?.AudioManager?.PlayAudio(
            LooksOpen(world, x, bottomY, z) ? "Resources/Audio/DoorOpen.ogg" : "Resources/Audio/DoorClose.ogg",
            GameContext.Current.AudioManager.SfxVol);
            */
    }
}
