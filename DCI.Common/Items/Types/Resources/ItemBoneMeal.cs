using DCI.Core;
using DCI.GameEntity;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Utils;

namespace DCI.Items;

public class ItemBoneMeal : Item
{
    public override ItemType Type => ItemType.BoneMeal;
    public override string Name => "Bone Meal";
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(0, 8);
    public override int MaxStackSize => 64;
    private const float MUSHROOM_GROW_CHANCE = 0.4f;

    public override bool OnUse(World world, Vector3i blockPos, Vector3i? placePos)
    {
        var block = world.GetBlock(blockPos.X, blockPos.Y, blockPos.Z);

        if (block is BlockType.WheatStage0 or BlockType.WheatStage1 or BlockType.WheatStage2 or BlockType.WheatStage3)
        {
            world.SetBlock(blockPos.X, blockPos.Y, blockPos.Z, BlockType.WheatStage4);
            world.SetChunkAsModified(blockPos.X, blockPos.Y, blockPos.Z);
            return true;
        }

        if (block == BlockType.Sapling)
        {
            world.GrowTree(blockPos.X, blockPos.Y, blockPos.Z,
                (TreeShape)world.GetMetadata(blockPos.X, blockPos.Y, blockPos.Z),
                GameContext.Current.GameRandom);
            return true;
        }

        if (block is BlockType.BrownMushroom or BlockType.RedMushroom)
        {
            var rng = GameContext.Current.GameRandom;
            if (rng.NextSingle() < MUSHROOM_GROW_CHANCE)
            {
                world.GrowHugeMushroom(blockPos.X, blockPos.Y, blockPos.Z, block == BlockType.RedMushroom, rng);
            }
            return true;
        }

        if (block == BlockType.Grass)
        {
            GrowGrassAround(world, blockPos, GameContext.Current.GameRandom);
            return true;
        }

        return false;
    }

    private static void GrowGrassAround(World world, Vector3i origin, Random random)
    {
        for (int attempt = 0; attempt < 128; attempt++)
        {
            int x = origin.X, y = origin.Y + 1, z = origin.Z;
            bool reached = true;

            for (int step = 0; step < attempt / 16; step++)
            {
                x += random.Next(3) - 1;
                y += (random.Next(3) - 1) * random.Next(3) / 2;
                z += random.Next(3) - 1;

                if (world.GetBlock(x, y - 1, z) != BlockType.Grass || BlockRegistry.IsSolid(world.GetBlock(x, y, z)))
                {
                    reached = false;
                    break;
                }
            }

            if (!reached || world.GetBlock(x, y, z) != BlockType.Air)
                continue;

            var plant = random.Next(10) != 0 ? BlockType.GrassTuft
                : random.Next(3) != 0 ? BlockType.YellowFlower : BlockType.RedFlower;
            world.SetBlock(x, y, z, plant);
            world.SetChunkAsModified(x, y, z);
        }
    }

    public override bool OnUseOnEntity(World world, Entity target)
    {
        if (target is not Sheep sheep || sheep.IsSheared || sheep.SheepWoolColor == Sheep.WoolColor.White)
            return false;

        sheep.SheepWoolColor = Sheep.WoolColor.White;
        return true;
    }
}