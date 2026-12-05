using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Terrain.Infinite;

namespace DCI.Server;

public sealed class ServerPlayer
{
    public int EntityId;
    public string Name = "";
    public ServerConnection Connection = null;
    public Player Entity = null!;
    public PlayerInventory Inventory = new();
    
    public Vector3 Position
    {
        get => Entity.Position;
        set => Entity.Position = value;
    }

    public float Yaw, Pitch;
    public short HeldSlot;
    public int ViewDistanceChunks = 8;
    public bool IsOp;

    public byte OpenWindowId;
    public ItemStack? Cursor;
    public readonly CraftingGrid InventoryGrid = new(2, 2);

    public WindowSession InventoryWindow = null!;

    public readonly short[] SentArmor = [-1, -1, -1, -1];
    public int SentStuckArrows;

    public Vector3 LastGoodPosition;
    public bool HasMoved = true;

    public float WalkDistance;
    public int NextStepDistance = 1;

    public int Dim;

    public bool IsDead;

    public bool IsSneaking;
    public const long NOT_SLEEPING = -1_000_000_000L;
    public long SleepingSinceTick = NOT_SLEEPING;
    public Entity? RiddenVehicle;
    public float FallDistance;
    public float LastY;
    public int HurtCooldownTicks;

    public int BreathTicks;
    public int DrownCooldownTicks;
    public int FireTicks;
    public int LavaCooldownTicks;
    public int BurnCooldownTicks;

    public void ResetEnvironment(int breathTicks)
    {
        BreathTicks = breathTicks;
        DrownCooldownTicks = 0;
        FireTicks = 0;
        LavaCooldownTicks = 0;
        BurnCooldownTicks = 0;
    }
    public long LastKeepAlive = Environment.TickCount64;

    public Vector3i? DiggingAt;
    public long DiggingSinceTick;

    public readonly HashSet<ChunkCoord> SentChunks = new();
    public readonly HashSet<int> TrackedEntities = new();

    public readonly HashSet<int> TrackedDrops = new();
}