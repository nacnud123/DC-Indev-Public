using DCI.GameEntity;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Utils;

namespace DCI.Items;

public class ItemBoat : Item
{
    public override ItemType Type => ItemType.Boat;
    public override string Name => "Boat";
    
    public override TextureCoords ItemCoords => UvHelper.FromTileCoords(14, 3);

    public override bool OnUse(World world, Vector3i blockPos, Vector3i? placePos)
    {
        /*if (world.GetBlock(blockPos.X, blockPos.Y, blockPos.Z) != BlockType.Water)
            return false;*/

        var spawnPos = new Vector3(blockPos.X + 0.5f, blockPos.Y + 1f, blockPos.Z + 0.5f);
        world.AddEntity(new BoatEntity(spawnPos));
        return true;
    }
}
