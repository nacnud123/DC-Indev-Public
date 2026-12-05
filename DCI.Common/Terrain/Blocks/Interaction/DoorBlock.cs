namespace DCI.Terrain.Blocks.Interaction;

public static class DoorBlock
{
    public static bool IsDoor(BlockType t) => t is BlockType.WoodDoor or BlockType.IronDoor;
}