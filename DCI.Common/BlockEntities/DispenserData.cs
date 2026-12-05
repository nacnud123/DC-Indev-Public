using DCI.GameEntity;
using DCI.Items;
using DCI.Terrain;

namespace DCI.BlockEntities;

public class DispenserData : IBlockEntity, ISlotContainer
{
    public const int SLOTS = 9;
    
    public Vector3i Position { get; set; }
    private readonly ItemStack?[] mSlots = new ItemStack?[SLOTS];

    public DispenserData(Vector3i position) => Position = position;

    public ItemStack? GetSlot(int index) => mSlots[index];
    public void SetSlot(int index, ItemStack? stack) => mSlots[index] = stack;

    public ItemStack? TakeOneRandom(Random rng)
    {
        int filled = 0;
        for (int i = 0; i < SLOTS; i++)
        {
            if (mSlots[i] != null)
                filled++;
        }

        if (filled == 0)
            return null;
        int pick = rng.Next(filled);
        for (int i = 0; i < SLOTS; i++)
        {
            if(mSlots[i] is not { } slot)
                continue;
            
            if(pick-- > 0)
                continue;

            mSlots[i] = slot.Count > 1 ? slot.WithCount(slot.Count - 1) : null;
            return slot.WithCount(1);
        }

        return null;
    }

    public void DropContents(World world)
    {
        var center = new Vector3(Position.X + .5f, Position.Y + .5f, Position.Z + .5f);
        foreach (var item in mSlots)
        {
            if(item.HasValue)
            {
                world.AddEntity(new DroppedItemEntity(center, item.Value));
            }
        }
    }
}