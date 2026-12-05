using DCI.Items;

namespace DCI.BlockEntities;

/// <summary>A plain grid of slots (chests, dispensers), so one screen can show any of them.</summary>
public interface ISlotContainer
{
    ItemStack? GetSlot(int index);
    void SetSlot(int index, ItemStack? stack);
}
