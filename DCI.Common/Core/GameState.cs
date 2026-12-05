namespace DCI.Core;

/// <summary>Which update and render path the client is running.</summary>
public enum GameState
{
    Playing,
    Paused,
    MainMenu,
    Inventory,
    Crafting,
    Furnace,
    Chest,
    DoubleChest,
    Dispenser,
    Loading,
    Died,
    Connecting,
    Disconnected,
    Sleeping,
    SignEdit,
    Achievements,
    Saving,
    Error
}
