using DCI.BlockEntities;
using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain.Voltite;
using DCI.Utils;

namespace DCI.Terrain.Blocks.Voltite;

public class BlockDispenser : Block
{
    public override MeshShape MeshShape => MeshShape.SixWay;

    public override BlockType Type => BlockType.Dispenser;
    public override string Name => "Dispenser";
    public override float Hardness => 3.5f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Stone;
    public override ToolType PreferredTool => ToolType.Pickaxe;
    public override ToolTier MinimumTier => ToolTier.Wood;
    public override int TickRate => 4;

    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(7, 8);
    public override TextureCoords SideTextureCoords => TopTextureCoords;
    public override TextureCoords BottomTextureCoords => TopTextureCoords;
    public override TextureCoords FrontTextureCoords => UvHelper.FromTileCoords(11, 8);

    public override ItemStack? GetDrop(byte metadata) => ItemStack.FromBlock(BlockType.Dispenser);

    private static readonly Dictionary<(int, int, int), bool> sLastPowered = new();

    public override void OnPlaced(World world, int x, int y, int z) => world.ScheduleBlockTick(x, y, z);

    public override void ScheduledTick(World world, int x, int y, int z, Random random)
    {
        var key = (x, y, z);
        bool powered = VoltiteEngine.IsPositionPowered(world, x, y, z);
        bool was = sLastPowered.TryGetValue(key, out var lp) && lp;

        if (powered == was)
            return;

        sLastPowered[key] = powered;
        if (powered)
        {
            Fire(world, x, y, z, random);
        }
    }

    public override void OnRemoved(World world, int x, int y, int z, byte oldMetadata)
    {
        sLastPowered.Remove((x, y, z));
        BlockEntityManager.DestroyAt(new Vector3i(x, y, z), world);
    }

    private static void Fire(World world, int x, int y, int z, Random rng)
    {
        var data = BlockEntityManager.GetDispenserIfExists(new Vector3i(x, y, z));
        var item = data?.TakeOneRandom(rng);
        if (item is not { } stack)
        {
            GameContext.Current.AudioManager.PlayAudio("Resources/Audio/Click.ogg",
                GameContext.Current.AudioManager.SfxVol);
            return;
        }

        int facing = world.GetMetadata(x, y, z);
        var dir = Facing6.ToVector(facing);
        var muzzle = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) + dir * 0.7f;

        if (!stack.IsBlock && stack.Item == ItemType.Arrow)
        {
            var arrowOwner = world.NearestPlayerTo(muzzle);
            if (arrowOwner != null)
            {
                world.AddEntity(new ArrowEntity(arrowOwner, muzzle, dir));
                return;
            }
        }

        var drop = new DroppedItemEntity(muzzle, stack);

        drop.Velocity = dir * 4f + new Vector3(0f, 1.5f, 0f) + new Vector3(
            (rng.NextSingle() - 0.5f) * 0.6f, 0f, (rng.NextSingle() - 0.5f) * 0.6f);
        world.AddEntity(drop);
    }
}