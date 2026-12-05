
using DCI.Core;
using DCI.GameEntity;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Utils;

namespace DCI.Items;

/// <summary>Places a painting entity, picking a random size from whichever variants fit the target wall.</summary>
public class ItemPainting : Item
{
    public override ItemType Type => ItemType.Painting;
    public override string Name => "Painting";
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(2, 7);
    public override int MaxStackSize => 64;

    public override bool OnUse(World world, Vector3i blockPos, Vector3i? placePos)
    {
        if (!placePos.HasValue)
            return false;

        var diff = placePos.Value - blockPos;
        byte facing;
        if (diff.Z == -1)       facing = 0;
        else if (diff.Z == 1)   facing = 1;
        else if (diff.X == 1)   facing = 2;
        else if (diff.X == -1)  facing = 3;
        else return false;

        var candidates = new List<PaintingEntity>();
        foreach (var def in PaintingRegistry.All)
        {
            var candidate = new PaintingEntity(blockPos, facing, def);
            if (candidate.IsValidSurface(world))
            {
                candidates.Add(candidate);
            }
        }

        if (candidates.Count == 0)
            return false;

        var chosen = candidates[GameContext.Current.GameRandom.Next(candidates.Count)];
        world.AddEntity(chosen);
        return true;
    }
}
