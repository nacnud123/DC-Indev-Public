using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain.Voltite;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Voltite;

/// <summary>Momentary switch: right click presses it and powers its neighbours until ScheduledTick pops it back out</summary>
public class BlockButton : Block
{
    public override MeshShape MeshShape => MeshShape.Button;

    public override (Vector3 Min, Vector3 Max) GetBounds(World world, int x, int y, int z) =>
        Box(GetLocalBounds(world.GetMetadata(x, y, z)));

    public override BlockType Type => BlockType.StoneButton;
    public override string Name => "Button";
    public override RenderingType RenderType => RenderingType.Flat;
    public override bool IsSolid => false;
    public override bool NeedsSupportBelow => true;
    public override float Hardness => 0.5f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Stone;
    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(BlockType.StoneButton);
    public override TextureCoords SideTextureCoords => BlockRegistry.GetSideTexture(BlockType.Stone);
    public override TextureCoords TopTextureCoords => BlockRegistry.GetTopTexture(BlockType.Stone);
    public override TextureCoords BottomTextureCoords => BlockRegistry.GetBottomTexture(BlockType.Stone);
    public override Vector3 BoundsMin => new(5f / 16f, 6f / 16f, 7f / 16f);
    public override Vector3 BoundsMax => new(11f / 16f, 10f / 16f, 9f / 16f);
    public override bool IsTransparent => true;
    public override int LightOpacity => 0;

    public override int TickRate => Core.TickSystem.TPS;

    public const int ON_BIT = 8;
    public static bool IsOn(int meta) => (meta & ON_BIT) != 0;

    private const float WIDTH = 6f / 16f;
    private const float HEIGHT = 4f / 16f;
    private const float DEPTH_OUT = 2f / 16f;
    private const float DEPTH_IN = 1f / 16f;

    public static (float x0, float y0, float z0, float x1, float y1, float z1) GetLocalBounds(int meta)
    {
        int facing = meta & 7;
        float depth = IsOn(meta) ? DEPTH_IN : DEPTH_OUT;
        const float wLo = 0.5f - WIDTH / 2f, wHi = 0.5f + WIDTH / 2f;
        const float yLo = 0.5f - HEIGHT / 2f, yHi = 0.5f + HEIGHT / 2f;

        return facing switch
        {
            1 => (wLo, yLo, 0f, wHi, yHi, depth),
            2 => (wLo, yLo, 1f - depth, wHi, yHi, 1f),
            3 => (1f - depth, yLo, wLo, 1f, yHi, wHi),
            4 => (0f, yLo, wLo, depth, yHi, wHi),
            _ => (wLo, 0f, 0.5f - HEIGHT / 2f, wHi, depth, 0.5f + HEIGHT / 2f),
        };
    }

    /// <summary>Switched on, it powers the block it's attached to; breaking it has to reach past that block</summary>
    public override void OnRemoved(World world, int x, int y, int z, byte oldMetadata)
    {
        if (IsOn(oldMetadata))
        {
            VoltiteEngine.NotifyNeighbors(world, x, y, z, oldMetadata);
        }
    }

    public override bool OnRightClick(World world, int x, int y, int z)
    {
        int meta = world.GetMetadata(x, y, z);
        if (IsOn(meta))
            return true;

        world.SetMetadata(x, y, z, (byte)(meta | ON_BIT));
        world.SetChunkAsModified(x, y, z);
        world.ScheduleBlockTick(x, y, z);
        VoltiteEngine.NotifyNeighbors(world, x, y, z);

        GameContext.Current?.AudioManager?.PlayAudio("Resources/Audio/Voltite/LeverClick.ogg",
            GameContext.Current.AudioManager.SfxVol);
        return true;
    }

    public override void ScheduledTick(World world, int x, int y, int z, Random random)
    {
        int meta = world.GetMetadata(x, y, z);
        if (!IsOn(meta))
            return;

        world.SetMetadata(x, y, z, (byte)(meta & ~ON_BIT));
        world.SetChunkAsModified(x, y, z);
        VoltiteEngine.NotifyNeighbors(world, x, y, z);
        
        GameContext.Current?.AudioManager?.PlayAudio("Resources/Audio/Click.ogg", GameContext.Current.AudioManager.SfxVol);
    }
}
