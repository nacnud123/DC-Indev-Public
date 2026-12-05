using DCI.Core;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Utils;

namespace DCI.Items;

/// <summary>The egg's icon tinted per mob: spawns its mob on the clicked face, or sets a monster spawner to it.</summary>
public class ItemSpawnEgg : Item
{
    private readonly ItemType mType;
    private readonly int mKind;
    private readonly Vector3 mTint;

    public ItemSpawnEgg(ItemType type, string spawnerKind, int rgb)
    {
        mType = type;
        mKind = BlockMobSpawner.KindIndex(spawnerKind);
        if (mKind < 0)
            throw new ArgumentException($"No spawner kind {spawnerKind}");
        mTint = new Vector3((rgb >> 16 & 0xFF) / 255f, (rgb >> 8 & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }

    public override ItemType Type => mType;
    public override string Name => $"Spawn {BlockMobSpawner.Kinds[mKind].Name}";
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(4, 6);
    public override int MaxStackSize => 64;
    public override Vector3 IconTint => mTint;

    public override bool OnUse(World world, Vector3i blockPos, Vector3i? placePos)
    {
        if (world.GetBlock(blockPos.X, blockPos.Y, blockPos.Z) == BlockType.MobSpawner)
        {
            world.SetMetadata(blockPos.X, blockPos.Y, blockPos.Z, (byte)mKind);
            world.SetChunkAsModified(blockPos.X, blockPos.Y, blockPos.Z);
            GameContext.Current.ShowTransient($"Spawner: {BlockMobSpawner.Kinds[mKind].Name}", 2f);
            return true;
        }

        if (placePos is not { } at)
            return false;

        var mob = BlockMobSpawner.Kinds[mKind].Make(new Vector3(at.X + 0.5f, at.Y, at.Z + 0.5f));
        mob.Yaw = GameContext.Current.GameRandom.NextSingle() * MathF.Tau;
        world.AddEntity(mob);
        return true;
    }
}
