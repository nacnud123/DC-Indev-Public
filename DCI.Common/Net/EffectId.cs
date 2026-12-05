namespace DCI.Net;

/// <summary>World effect ids sent in SoundEffect; carries no volume, since each client attenuates for itself.</summary>
public enum EffectId
{
    BlockBreak = 2001,
    Splash = 2002,
    DoorToggle = 1003,
    Extinguish = 1004,
    
    NoteBlock = 3000,
    PistonOut = 3001,
    PistonIn = 3002,
    PlayRecord = 3003,
    ExplosionPuffs = 3004,
    TameResult = 3005,
    Lightning = 3006,
    Ignite = 3007,
    FireCrackle = 3008,
    LavaBubble = 3009,
    ItemFizz = 3010,
    PortalHum = 3011,
    PortalCreate = 3012,
    Evaporate = 3013,
    Throw = 3014,
    MobSound = 3015,
    ItemBreak = 3016,
    /// <summary>A thrown item bursting; data packs the impact point in the cell (7 bits per axis) and the ItemType above</summary>
    ThrownBurst = 3017,
    WaterFlow = 3018,
    ChestSound = 3019,
}
