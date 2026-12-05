using DCI.Audio;
using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Particles;
using DCI.Terrain;

namespace DCI.Core;

/// <summary>What shared code needs from its host; Game implements it on the client, ServerGameContext on the server.</summary>
public interface IGameContext
{
    World GetWorld { get; }

    Player GetPlayer { get; }

    Random GameRandom { get; }

    IAudioManager AudioManager { get; }
    IParticleSpawner ParticleSystem { get; }

    PlayerInventory? PlayerInventory { get; }
    IHotbar? Hotbar { get; }

    bool IsCreative { get; }

    Difficulty Difficulty { get; }

    float TimeOfDay { get; }

    WorldGenSettings GetWorldGenSettings { get; }

    GameState CurrentState { get; }

    void SwitchActiveWorld(World newWorld, Vector3 newPlayerPosition);

    void OpenContainer(BlockType block, Vector3i pos);
    void CloseContainerFor(BlockType block);
    void OpenSignEdit(Vector3i pos);
    void CloseSignEdit();
    void CloseContainer();

    void StartSleeping(Vector3i bedPos);
    void ShowTransient(string message, float seconds);
    void PlayEffect(EffectId effect, Vector3i pos, int data);

    /// <summary>A piston moved a player; a server must tell their client or it undoes the push.</summary>
    void OnPlayerPushed(Player player);

    void NotifyVariantChanged(Entity entity);

    void NotifyArmSwing(Entity entity);

    void PlayCaveSound(Vector3 position);
}

/// <summary>What shared code asks the hotbar UI, which is an ImGui screen and can't live in Common.</summary>
public interface IHotbar
{
    int SelectedSlotIndex { get; }
    ItemStack? GetSelectedStack();
}

/// <summary>The current host, behind an interface Common owns, keeping Silk.NET, ImGui and SFML out of Common.</summary>
public static class GameContext
{
    private static IGameContext? sCurrent;

    public static IGameContext Current =>
        sCurrent ?? throw new InvalidOperationException(
            "No IGameContext bound. The host (Game or the dedicated server) must call " +
            "GameContext.Bind() during startup, before any world or entity code runs.");

    public static bool IsBound => sCurrent != null;

    public static void Bind(IGameContext context) => sCurrent = context;

    public static void Unbind() => sCurrent = null;
}
