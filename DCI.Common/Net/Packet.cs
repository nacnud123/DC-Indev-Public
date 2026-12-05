namespace DCI.Net;

/// <summary>A packet read off the socket but not yet handled; a misread body only breaks its own handler.</summary>
public readonly struct Packet
{
    public readonly PacketId Id;

    public readonly byte[] Body;

    public Packet(PacketId id, byte[] body)
    {
        Id = id;
        Body = body;
    }

    public static Packet Read(NetStream s)
    {
        // Two statements, since ReadBody needs the id read first
        var id = s.ReadPacketId();
        return new Packet(id, PacketLayout.ReadBody(id, s));
    }

    /// <summary>A reader over the body; read fields in PacketLayout's order for this id.</summary>
    public NetStream OpenBody() => new(new MemoryStream(Body, writable: false));

    public override string ToString() => $"{Id} (0x{(byte)Id:X2}, {Body.Length} byte body)";
}
