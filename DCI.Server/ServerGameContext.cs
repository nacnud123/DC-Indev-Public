
using DCI.Audio;
using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Particles;
using DCI.Terrain;

namespace DCI.Server;

/// <summary>The server's host: container methods do nothing and local player members are null; server code uses World.Players</summary>
public sealed class ServerGameContext : IGameContext
{
    private readonly DCIServer mServer;

    public ServerGameContext(DCIServer server, WorldGenSettings settings)
    {
        mServer = server;
        GetWorldGenSettings = settings;
    }

    /// <summary>Set once the world is built, not in the constructor: LightingEngine reads this context while World's constructor still runs</summary>
    public World? World;

    public World GetWorld => World!;

    internal ServerPlayer? ActingPlayer;

    public Player GetPlayer => ActingPlayer?.Entity!;

    public Random GameRandom { get; } = new();

    public IAudioManager AudioManager { get; } = new NullAudioManager();
    public IParticleSpawner ParticleSystem { get; } = new NullParticleSpawner();

    public PlayerInventory? PlayerInventory => ActingPlayer?.Inventory;
    public IHotbar? Hotbar => ActingPlayer is { } p ? new ServerHotbar(p) : null;

    private sealed class ServerHotbar(ServerPlayer player) : IHotbar
    {
        public int SelectedSlotIndex => Math.Clamp((int)player.HeldSlot, 0, PlayerInventory.HOTBAR_SLOTS - 1);
        public ItemStack? GetSelectedStack() => player.Inventory.GetSlot(PlayerInventory.HOTBAR_START + SelectedSlotIndex);
    }

    public bool IsCreative => mServer.IsCreative;

    public Difficulty Difficulty => mServer.Difficulty;

    public float TimeOfDay => mServer.TimeOfDay;

    public WorldGenSettings GetWorldGenSettings { get; }

    public GameState CurrentState => GameState.Playing;

    public void SwitchActiveWorld(World newWorld, Vector3 newPlayerPosition) { }

    public void OpenContainer(BlockType block, Vector3i pos) { }
    public void CloseContainerFor(BlockType block) { }
    public void OpenSignEdit(Vector3i pos)
    {
        if (ActingPlayer is { } player)
        {
            mServer.SendTo(player, PacketId.OpenSignEditor, w =>
            {
                w.WriteInt(pos.X);
                w.WriteInt(pos.Y);
                w.WriteInt(pos.Z);
            });
        }
    }

    public void CloseSignEdit()
    {
    }

    public void StartSleeping(Vector3i bedPos)
    {
        if (ActingPlayer is { } player)
        {
            mServer.NotifySleeping(player);
        }
    }

    public void ShowTransient(string message, float seconds)
    {
        if (ActingPlayer is { } player)
        {
            mServer.SendTo(player, PacketId.ChatMessage, w => w.WriteString(message));
        }
    }

    public void PlayEffect(EffectId effect, Vector3i pos, int data) => mServer.BroadcastEffect(pos, effect, data);

    public void OnPlayerPushed(Player player) => mServer.NotifyPushed(player);
    
    public void CloseContainer() { }

    public void NotifyVariantChanged(Entity entity) => mServer.BroadcastVariant(entity);

    public void NotifyArmSwing(Entity entity) => mServer.BroadcastArmSwing(entity);

    public void PlayCaveSound(Vector3 position)
    {
    }
}
