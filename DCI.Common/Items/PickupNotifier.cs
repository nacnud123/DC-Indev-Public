namespace DCI.Items;

/// <summary>Lets pickup code tell whatever UI is listening that the local player collected something.</summary>
public static class PickupNotifier
{
    public static event Action<ItemStack>? ItemCollected;

    public static void Raise(ItemStack stack) => ItemCollected?.Invoke(stack);
}
