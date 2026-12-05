using DCI.GameEntity;

namespace DCI.Net;

/// <summary>Per mob state sent beyond position (slime size, wool, saddle...), as metadata INDEX.</summary>
public static class EntityVariant
{
    public const int INDEX = 16;
    public const int STUCK_ARROWS_INDEX = 9;
    private const int SHEARED_BIT = 0x10;

    public static bool TryGet(Entity entity, out byte value)
    {
        switch (entity)
        {
            case Slime slime:
                value = (byte)slime.Size;
                return true;
            case Sheep sheep:
                value = (byte)((byte)sheep.SheepWoolColor | (sheep.IsSheared ? SHEARED_BIT : 0));
                return true;
            case Pig pig:
                value = (byte)(pig.IsSaddled ? 1 : 0);
                return true;
            case Ghast g:
                value = (byte)(g.IsCharging ? 1 : 0);
                return true;
            case Wolf wolf:
                value = wolf.WolfAI.VariantFlags;
                return true;
            case Stalker stalker:
                value = (byte)(stalker.IsPowered ? 1 : 0);
                return true;
            default:
                value = 0;
                return false;
        }
    }

    public static void Apply(Entity entity, int value)
    {
        if (entity is Sheep sheep)
        {
            sheep.SheepWoolColor = (Sheep.WoolColor)(value & 0x0F);
            sheep.IsSheared = (value & SHEARED_BIT) != 0;
        }
        else if (entity is Pig pig)
        {
            pig.IsSaddled = (value & 1) != 0;
        }
        else if (entity is Ghast ghast)
        {
            ghast.SetChargingFromNetwork((value & 1) != 0);
        }
        else if (entity is Wolf wolf)
        {
            wolf.WolfAI.ApplyVariantFlags(value);
        }
        else if (entity is Stalker stalker)
        {
            stalker.IsPowered = (value & 1) != 0;
        }
    }

    /// <summary>Slime size is fixed at construction, so it is read before the mob exists rather than applied after.</summary>
    public static int SlimeSize(Dictionary<int, int> metadata) =>
        metadata.TryGetValue(INDEX, out int size) && size > 0 ? size : 1;
}
