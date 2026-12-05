using DCI.Items;
using DCI.Rendering;
using DCI.Terrain.Voltite;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Voltite;

public abstract class BlockVoltiteTorch : Block
{
    public override (Vector3 Min, Vector3 Max) GetBounds(World world, int x, int y, int z) =>
        world.GetMetadata(x, y, z) is var meta and > 0 ? BlockTorch.GetWallTorchBounds(meta - 1) : (BoundsMin, BoundsMax);

    public override Vector3 BoundsMin => BlockTorch.GetWallTorchBounds(-1).min;
    public override Vector3 BoundsMax => BlockTorch.GetWallTorchBounds(-1).max;

    protected abstract bool IsLit { get; }
    public override RenderingType RenderType => RenderingType.Torch;
    public override bool IsSolid => false;
    public override bool NeedsSupportBelow => true;
    public override float Hardness => 0f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Wooden;
    public override int LightOpacity => 0;

    public override int TickRate => 1;

    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(BlockType.VoltiteTorchLit);

    public static Direction Attachment(int meta) => BlockLever.Face(meta);

    public override TextureCoords InventoryTextureCoords => UvHelper.FromTileCoords(2, 8);

    /// <summary>Placing/breaking must reach past the powered block above, beyond SetBlock's neighbour ticks</summary>
    public override void OnPlaced(World world, int x, int y, int z) => VoltiteEngine.NotifyNeighbors(world, x, y, z);

    public override void OnRemoved(World world, int x, int y, int z, byte oldMetadata) =>
        VoltiteEngine.NotifyNeighbors(world, x, y, z, oldMetadata);

    public static int GetEmittedPower(World world, int x, int y, int z, Direction toward)
    {
        int meta = world.GetMetadata(x, y, z);
        bool lit = world.GetBlock(x, y, z) == BlockType.VoltiteTorchLit;
        return lit && toward != Attachment(meta) ? VoltiteEngine.MAX_POWER : 0;
    }

    private static readonly Dictionary<(int, int, int), List<long>> sRecentToggles = new();
    private const int BURNOUT_WINDOW_TICKS = 100;
    private const int BURNOUT_THRESHOLD = 8;

    private static bool WouldBurnOut(World world, int x, int y, int z)
    {
        var key = (x, y, z);
        if (!sRecentToggles.TryGetValue(key, out var list))
            sRecentToggles[key] = list = new List<long>();

        list.RemoveAll(t => world.Ticks - t > BURNOUT_WINDOW_TICKS);
        list.Add(world.Ticks);
        return list.Count > BURNOUT_THRESHOLD;
    }

    public override void ScheduledTick(World world, int x, int y, int z, Random random)
    {
        int meta = world.GetMetadata(x, y, z);
        var attach = Attachment(meta);
        var support = Directions.Offset(new Vector3i(x, y, z), attach);
        // Only strong power into the support turns it off, so a torch beside it doesn't
        bool attachmentPowered = VoltiteEngine.IsStronglyPowered(world, support);

        if (IsLit && attachmentPowered)
        {
            Flip(world, x, y, z, meta, toLit: false);
        }
        else if (!IsLit && !attachmentPowered && !WouldBurnOut(world, x, y, z))
        {
            Flip(world, x, y, z, meta, toLit: true);
        }
    }

    private static void Flip(World world, int x, int y, int z, int meta, bool toLit)
    {
        world.SetBlock(x, y, z, toLit ? BlockType.VoltiteTorchLit : BlockType.VoltiteTorchOff);
        world.SetMetadata(x, y, z, (byte)meta);
        world.SetChunkAsModified(x, y, z);
        VoltiteEngine.NotifyNeighbors(world, x, y, z);
    }
}