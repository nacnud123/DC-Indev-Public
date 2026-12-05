using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain.Voltite;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Voltite;

public abstract class BlockVoltiteRepeater : Block
{
    public override MeshShape MeshShape => MeshShape.Repeater;

    protected abstract bool IsOn { get; }
    public override RenderingType RenderType => RenderingType.Normal;

    public override bool IsSolid => false;
    public override bool NeedsSupportBelow => true;
    public override float Hardness => 0f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Wooden;
    public override int LightOpacity => 0;
    public override bool IsTransparent => true;
    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(BlockType.VoltiteRepeaterOff);
    public override Vector3 BoundsMax => new(1f, 2f / 16f, 1f);
    public override int TickRate => 1;

    public override bool UsesItemAtlas => true;
    public override TextureCoords ItemIconTextureCoords => UvHelper.FromTileCoords(7, 7);

    public static int Facing(int meta) => meta & 3;
    public static int DelayTier(int meta) => (meta >> 2) & 3;
    public static int DelayTicks(int meta) => (DelayTier(meta) + 1) * 2;

    public override bool OnRightClick(World world, int x, int y, int z)
    {
        int meta = world.GetMetadata(x, y, z);
        int nextTier = (DelayTier(meta) + 1) & 3;
        world.SetMetadata(x, y, z, (byte)((meta & 3) | (nextTier << 2)));
        world.SetChunkAsModified(x, y, z);
        
        GameContext.Current?.AudioManager?.PlayAudio("Resources/Audio/Voltite/LeverClick.ogg", GameContext.Current.AudioManager.SfxVol);
        return true;
    }

    public static readonly Dictionary<(int, int, int), (long due, bool toOn)> Pending = new();

    public override void ScheduledTick(World world, int x, int y, int z, Random random)
    {
        var key = (x, y, z);
        int meta = world.GetMetadata(x, y, z);

        if (Pending.TryGetValue(key, out var pending))
        {
            if (world.Ticks >= pending.due)
            {
                Flip(world, x, y, z, meta, pending.toOn);
                Pending.Remove(key);
            }
            else
            {
                world.ScheduleBlockTick(x, y, z);
            }
            return;
        }

        bool inputPowered = IsInputPowered(world, x, y, z, meta);
        if (inputPowered != IsOn)
        {
            Pending[key] = (world.Ticks + DelayTicks(meta), inputPowered);
            world.ScheduleBlockTick(x, y, z);
        }
    }

    private static bool IsInputPowered(World world, int x, int y, int z, int meta)
    {
        var back = BackOffset(Facing(meta));
        // Direction from the back neighbour toward this repeater, the same as its facing
        var toward = Facing(meta) switch
        {
            0 => Direction.North,
            1 => Direction.South,
            2 => Direction.East,
            _ => Direction.West
        };
        return VoltiteEngine.GetEmittedPower(world, x + back.dx, y, z + back.dz, toward) > 0;
    }

    private static void Flip(World world, int x, int y, int z, int meta, bool toOn)
    {
        world.SetBlock(x, y, z, toOn ? BlockType.VoltiteRepeaterOn : BlockType.VoltiteRepeaterOff);
        world.SetMetadata(x, y, z, (byte)meta);
        world.SetChunkAsModified(x, y, z);
        VoltiteEngine.NotifyNeighbors(world, x, y, z);
    }

    public static (int dx, int dz) BackOffset(int facing) => facing switch
    {
        0 => (0, 1),
        1 => (0, -1),
        2 => (-1, 0),
        _ => (1, 0),
    };

    public static (int dx, int dz) FrontOffset(int facing) => facing switch
    {
        0 => (0, -1),
        1 => (0, 1),
        2 => (1, 0),
        _ => (-1, 0)
    };
}