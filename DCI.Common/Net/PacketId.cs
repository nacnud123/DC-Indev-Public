namespace DCI.Net;

/// <summary>Packet ids, numbered to match protocol 14 so period reference material applies directly.</summary>
public enum PacketId : byte
{
    KeepAlive = 0x00, // no payload, just the id byte
    LoginRequest = 0x01, // to server: protocol, username, mapSeed(long), dimension(byte)

    // LoginRequest reply to client: entityId, empty string, mapSeed(long), dimension(byte)
    Handshake = 0x02, // to server: username; to client: connection hash (a lone dash means offline mode)
    ChatMessage = 0x03, // string, max 119 chars
    TimeUpdate = 0x04,
    EntityEquipment = 0x05, // to client: entityId, slot(short), itemId(short); the held item
    SpawnPosition = 0x06,
    UseEntity = 0x07, // to server: int fromEntity, int targetEntity, bool leftClick (attack or interact)
    UpdateHealth = 0x08, // short
    Respawn = 0x09,
    Player = 0x0A, // bool onGround
    PlayerPosition = 0x0B, // double x, stance, y, z + bool
    PlayerLook = 0x0C, // float yaw, pitch + bool
    PlayerPositionLook = 0x0D, // both of the above
    PlayerDigging = 0x0E, // byte status (0 start, 2 finish, 3 drop held stack, 4 drop one), int x, byte y, int z, byte face
    PlayerBlockPlacement = 0x0F, // int x, byte y, int z, byte direction, item
    HoldingChange = 0x10, // short slot
    Animation = 0x12, // int entityId, byte animate
    EntityAction = 0x13, // int entityId, byte action (1 crouch, 2 stand, 3 leave bed); crouching is relayed to others
    NamedEntitySpawn = 0x14, // int id, string name, int x,y,z (1/32), byte yaw, pitch, short item
    PickupSpawn = 0x15,
    CollectItem = 0x16,
    AddObject = 0x17,
    MobSpawn = 0x18,
    EntityPainting = 0x19, // int id, string art, int x, y, z, int facing
    EntityVelocity = 0x1C,
    AttachEntity = 0x27, // int riderId, int vehicleId (negative to get off), both directions
    EntityMetadata = 0x28, // int entityId, metadata stream, for a variant change after spawning
    DestroyEntity = 0x1D, // int entityId
    Entity = 0x1E, // int entityId, still alive with no movement
    EntityRelativeMove = 0x1F, // int id, sbyte dx, dy, dz
    EntityLook = 0x20,
    EntityLookRelMove = 0x21,
    EntityTeleport = 0x22, // int id, int x,y,z (1/32), byte yaw, pitch
    PreChunk = 0x32, // int x, int z, bool mode (true=allocate, false=drop)
    MapChunk = 0x33, // int x, short y, int z, byte sx, sy, sz (each minus 1), int len, byte[] data
    MultiBlockChange = 0x34,
    BlockChange = 0x35, // int x, byte y, int z, byte type, byte metadata
    Explosion = 0x3C,
    /// <summary>New/invalid state: byte reason, byte gameMode. 1 rain begins, 2 rain ends, 3 thunder, 4 game mode, 5 in bed, 6 woken.</summary>
    GameState = 0x46,
    SoundEffect = 0x3D, // int effectId, int x, byte y, int z, int data
    OpenWindow = 0x64,
    CloseWindow = 0x65,
    WindowClick = 0x66,
    SetSlot = 0x67,
    WindowItems = 0x68,
    UpdateProgressBar = 0x69, // byte windowId, short bar, short value: furnace cook and fuel bars
    WindowDrag = 0x6B, // ours: byte windowId, byte button, short count, count shorts of slots to spread the cursor stack over
    Transaction = 0x6A, // window confirm, the inventory ack
    UpdateSign = 0x82, // int x, short y, int z, 4 strings (both directions)

    OpenSignEditor = 0x87,

    PlayerSkin = 0x86, // ours, both directions: int entityId (0 before login), int length, byte[] png

    DisconnectKick = 0xFF, // string reason
}

public static class Protocol
{
    public const int VERSION = 1004;
}

public static class AnimationId
{
    public const byte SWING = 1, HURT = 2, DEATH = 3;
}

/// <summary>GameState reasons beyond weather and game mode</summary>
public static class GameStateReason
{
    public const byte GAME_MODE = 4, IN_BED = 5, WOKEN = 6;
}

public static class EntityActionId
{
    public const byte CROUCH = 1;
    public const byte UNCROUCH = 2;
    public const byte LEAVE_BED = 3;
}
