namespace DCI.Core;

public enum Difficulty
{
    Peaceful,
    Easy,
    Normal,
    Hard
}

public static class DifficultyRules
{
    /// <summary>Vanilla's EntityPlayer.attackEntityFrom scaling for damage from a mob or arrow.</summary>
    public static int ScaleMobDamage(int damage, Difficulty difficulty) => difficulty switch
    {
        Difficulty.Peaceful => 0,
        Difficulty.Easy => damage / 3 + 1,
        Difficulty.Hard => damage * 3 / 2,
        _ => damage,
    };
}