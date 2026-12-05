using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain.Voltite;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Voltite;

public class BlockLever : Block
{
    public override MeshShape MeshShape => MeshShape.Lever;

    public override (Vector3 Min, Vector3 Max) GetBounds(World world, int x, int y, int z) =>
        Box(GetLocalBounds(world.GetMetadata(x, y, z)));

    public override BlockType Type => BlockType.Lever;
    public override string Name => "Lever";
    public override RenderingType RenderType => RenderingType.Flat;
    public override bool IsSolid => false;
    public override bool NeedsSupportBelow => true;
    public override float Hardness => 0.5f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Wooden;
    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(BlockType.Lever);
    public override TextureCoords SideTextureCoords => BlockRegistry.GetSideTexture(BlockType.Planks);
    public override TextureCoords InventoryTextureCoords => UvHelper.FromTileCoords(3, 7);
    public override bool IsTransparent => true;
    public override int LightOpacity => 0;

    public const int ON_BIT = 8;
    public static bool IsOn(int meta) => (meta & ON_BIT) != 0;

    public static Direction Face(int meta) => (meta & 7) switch
    {
        1 => Direction.North, 2 => Direction.South, 3 => Direction.East, 4 => Direction.West,
        _ => Direction.Down,
    };

    public static (float x0, float y0, float z0, float x1, float y1, float z1) GetLocalBounds(int meta)
    {
        const float H = 3f / 16f, D = 6f / 16f;
        return (meta & 7) switch
        {
            1 => (.5f - H, .2f, 0f, .5f + H, .8f, D),
            2 => (.5f - H, .2f, 1f - D, .5f + H, .8f, 1f),
            3 => (1f - D, .2f, .5f - H, 1f, .8f, .5f + H),
            4 => (0f, .2f, .5f - H, D, .8f, .5f + H),
            _ => (.25f, 0f, .25f, .75f, .6f, .75f),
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
        world.SetMetadata(x, y, z, (byte)(meta ^ ON_BIT));
        world.SetChunkAsModified(x, y, z);
        VoltiteEngine.NotifyNeighbors(world, x, y, z);

        GameContext.Current?.AudioManager?.PlayAudio("Resources/Audio/Voltite/LeverClick.ogg",
            GameContext.Current.AudioManager.SfxVol);
        return true;
    }
}