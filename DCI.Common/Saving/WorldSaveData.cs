using System.Collections.Generic;

namespace DCI.Saving;

/// <summary>One serializable inventory slot; Type is either a BlockType or ItemType name string</summary>
[Serializable] public class SavedSlot
{
    public int Index;
    public bool IsBlock;
    public string Type = "";
    public int Count;
    public int Durability = -1;
    public byte Metadata;
    public int ExtraData;
}

[Serializable] public class SavedPainting
{
    public int AnchorX;
    public int AnchorY;
    public int AnchorZ;
    public byte Facing;
    public string ArtName = "";
}

/// <summary>Serializable snapshot of a world entity (mob or dropped item); Type is the entity class name</summary>
[Serializable] public class SavedEntity
{
    public string Type = "";
    public float X, Y, Z;
    public float Yaw;
    public int Health;
    public bool IsSheared;
    public int WoolColor = -1;
    public bool IsSaddled;
    public bool IsPowered;
    public string WolfOwner = "";
    public bool IsSitting;
    public int SlimeSize = 1;
    public bool IsAngry;

    public SerializableStack? Stack;
    
    public byte CartKind;
    public int Fuel;
    public List<SerializableChestSlot> Cargo = new();
}

/// <summary>One dimension's paintings and mobs, written by the server to entities.xml in that dimension's folder</summary>
[Serializable] public class SavedEntityFile
{
    public List<SavedPainting> Paintings = new();
    public List<SavedEntity> Entities = new();
}

[Serializable] public class WorldSaveData
{
    public int ID;
    public string WorldName;
    public int Seed;
    public DateTime LastPlayed;
    public DateTime Created;

    public float WorldTime;

    public int Dimension;

    public int WeatherState;
    public int WeatherTicksRemaining;

    public float PlayerX;
    public float PlayerY;
    public float PlayerZ;
    public float PlayerYaw;
    public float PlayerPitch;
    public bool HasPlayerPosition;

    public float WorldSpawnX, WorldSpawnY, WorldSpawnZ;
    public bool HasWorldSpawn;

    public bool IsCreative;
    /// <summary>0 Peaceful, 1 Easy, 2 Normal, 3 Hard; saves from before it was per world read as Normal</summary>
    public int Difficulty = (int)Core.Difficulty.Normal;
    public List<string> Achievements = new();

    public List<SavedSlot> Inventory = new();
    public List<SavedPainting> Paintings = new();
    public List<SavedEntity> Entities = new();
    public List<SavedPainting> NetherPaintings = new();
    public List<SavedEntity> NetherEntities = new();
    public bool EntitiesPerDimension;
    public int PlayerHealth = -1;
}