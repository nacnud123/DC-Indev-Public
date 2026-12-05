using DCI.GameEntity;
using DCI.Items;
using DCI.Core;
using DCI.Terrain;

namespace DCI.BlockEntities;

/// <summary>Data container for a furnace block; tick logic lives in <see cref="BlockEntityManager.TickFurnaces"/>.</summary>
public class FurnaceData : IBlockEntity
{
    public Vector3i Position { get; set; }

    public ItemStack? InputSlot;
    public ItemStack? FuelSlot;
    public ItemStack? OutputSlot;

    public int BurnTimeRemaining;
    public int SmeltProgress;
    public int CurrentFuelMax;

    public bool IsLit => BurnTimeRemaining > 0;

    public FurnaceData(Vector3i pos)
    {
        Position = pos;
    }

    public void DropContents(World world)
    {
        var center = new Vector3(Position.X + 0.5f, Position.Y + 0.5f, Position.Z + 0.5f);

        if (InputSlot.HasValue)
        {
            world.AddEntity(new DroppedItemEntity(center, InputSlot.Value));
        }

        if (FuelSlot.HasValue)
        {
            world.AddEntity(new DroppedItemEntity(center, FuelSlot.Value));
        }

        if (OutputSlot.HasValue)
        {
            world.AddEntity(new DroppedItemEntity(center, OutputSlot.Value));
        }

        InputSlot = FuelSlot = OutputSlot = null;
    }
}