using DCI.Rendering;

namespace DCI.Items;

public class ItemRecord : Item
{
    private readonly ItemType mType;
    private readonly string mName;
    private readonly TextureCoords mCoords;
    
    public int TrackId { get; }

    public ItemRecord(ItemType type, string name, TextureCoords coords, int trackId)
    {
        mType = type;
        mName = name;
        mCoords = coords;
        TrackId = trackId;
    }

    public override ItemType Type => mType;
    public override string Name => mName;
    public override TextureCoords ItemCoords => mCoords;
    public override int MaxStackSize => 1;

    public static int TrackOf(ItemType type) => ItemRegistry.Get(type) is ItemRecord r ? r.TrackId : 0;

    public static ItemType ItemFor(int trackId) => trackId switch
    {
        1 => ItemType.RecordCruise,
        2 => ItemType.RecordRain,
        _ => ItemType.None
    };
}