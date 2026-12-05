using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

public class BlockMobSpawner : Block
{
    public override BlockType Type => BlockType.MobSpawner;
    public override string Name => "Monster Spawner";
    public override float Hardness => 5.0f;
    public override BlockBreakMaterial BreakMaterial => BlockBreakMaterial.Stone;
    public override ToolType PreferredTool => ToolType.Pickaxe;
    public override ToolTier MinimumTier => ToolTier.Wood;
    public override int LightOpacity => 0;
    public override bool IsTransparent => true;
    public override ItemStack? GetDrop(byte metadata) => null;

    public override TextureCoords TopTextureCoords => UvHelper.FromTileCoords(12, 4);
    public override TextureCoords SideTextureCoords => TopTextureCoords;
    public override TextureCoords BottomTextureCoords => SideTextureCoords;

    public static readonly (string Name, Func<Vector3, Entity> Make, bool NeedsDark)[] Kinds =
    [
        ("Shambler", p => new Zombie(p), true),
        ("Bonewalker", p => new Skeleton(p), true),
        ("Skitterer", p => new Spider(p), true),
        ("Stalker", p => new Stalker(p), true),
        ("Gloop", p => new Slime(p, 2), false),
        ("Ashwalker", p => new ZombiePigman(p), false),
        ("Wolf", p => new Wolf(p), false),
        ("Squid", p => new Squid(p), false),
        ("Wailer", p => new Ghast(p), false),
        ("Pig", p => new Pig(p), false),
        ("Sheep", p => new Sheep(p), false),
        ("Cow", p => new Cow(p), false),
        ("Chicken", p => new Chicken(p), false),
    ];

    public static int KindIndex(string name) => Array.FindIndex(Kinds, k => k.Name == name);

    public override void RandomDisplayTick(World world, int x, int y, int z, Random random)
    {
        var particles = GameContext.Current?.ParticleSystem;
        if (particles == null)
            return;

        var inside = new Vector3(x + random.NextSingle(), y + random.NextSingle(), z + random.NextSingle());
        particles.SpawnFlameParticle(inside);
        particles.SpawnSmokeParticle(inside - new Vector3(0.5f, 0.7f, 0.5f));
    }

    public override void OnPlaced(World world, int x, int y, int z) => SpawnerIndex.Add(world, new Vector3i(x, y, z));

    public override void OnRemoved(World world, int x, int y, int z, byte oldMetadata) =>
        SpawnerIndex.Remove(world, new Vector3i(x, y, z));

    public override bool OnRightClick(World world, int x, int y, int z)
    {
        if (!GameContext.Current.IsCreative)
            return false;

        if (GameContext.Current.Hotbar?.GetSelectedStack() is { IsBlock: false } held && ItemRegistry.Get(held.Item) is ItemSpawnEgg)
            return false;

        int next = (world.GetMetadata(x, y, z) + 1) % Kinds.Length;
        world.SetMetadata(x, y, z, (byte)next);
        world.SetChunkAsModified(x, y, z);
        GameContext.Current.ShowTransient($"Spawner: {Kinds[next].Name}", 2f);
        return true;
    }
}