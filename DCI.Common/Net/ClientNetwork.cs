using System.Collections.Concurrent;
using System.Net.Sockets;

namespace DCI.Net;

public sealed class ClientNetwork
{
    public readonly ConcurrentQueue<Packet> Inbox = new();
    public bool IsConnected { get; private set; }
    public string? DisconnectReason { get; private set; }
    public int LocalEntityId { get; private set; }

    public long Seed { get; private set; }

    public int LocalDimension { get; private set; }

    private TcpClient mClient;
    private NetStream mIn, mOut;
    private readonly object mWriteLock = new();

    public async Task<bool> ConnectAsync(string address, string username)
    {
        try
        {
            var (host, port) = ParseAddress(address);

            mClient = new TcpClient();
            await mClient.ConnectAsync(host, port);
            mClient.NoDelay = true;

            // Buffered streams per direction, so each byte isn't its own syscall
            var stream = mClient.GetStream();
            mIn = new NetStream(new BufferedStream(stream, 8192));
            mOut = new NetStream(new BufferedStream(stream, 8192));
            IsConnected = true;

            // Handshake; the server's reply is an unused offline mode placeholder
            Send(PacketId.Handshake, w => w.WriteString(username));
            if (mIn.ReadPacketId() != PacketId.Handshake)
            {
                Fail("Protocol error");
                return false;
            }
            mIn.ReadString();

            Send(PacketId.LoginRequest, w =>
            {
                w.WriteInt(Protocol.VERSION);
                w.WriteString(username);
                w.WriteLong(0); // seed, ignored by server
                w.WriteByte(0); // dimension, ignored by server
            });

            var reply = mIn.ReadPacketId();
            if (reply == PacketId.DisconnectKick)
            {
                Fail(mIn.ReadString());
                return false;
            }

            if (reply != PacketId.LoginRequest)
            {
                Fail("Protocol error");
                return false;
            }

            LocalEntityId = mIn.ReadInt();
            mIn.ReadString();
            Seed = mIn.ReadLong();
            LocalDimension = mIn.ReadByte();

            new Thread(ReadLoop)
            {
                IsBackground = true,
                Name = "ClientNet"
            }.Start();
            return true;
        }
        catch (Exception e)
        {
            Fail(e.Message);
            return false;
        }
    }

    private void ReadLoop()
    {
        try
        {
            while (IsConnected)
            {
                var packet = Packet.Read(mIn!);

                // Handled here rather than queued, so the reason reaches the UI even if the game loop stops draining
                if (packet.Id == PacketId.DisconnectKick)
                {
                    Fail(packet.OpenBody().ReadString());
                    return;
                }

                Inbox.Enqueue(packet);
            }
        }
        catch (Exception e)
        {
            Fail(e.Message);
        }
    }

    public void Send(PacketId id, Action<NetStream> write)
    {
        if (!IsConnected)
            return;

        try
        {
            lock (mWriteLock)
            {
                mOut!.WritePacketId(id);
                write(mOut);
                mOut.Flush();
            }
        }
        catch (Exception e)
        {
            Fail(e.Message);
        }
    }

    private void Fail(string reason)
    {
        DisconnectReason ??= reason;
        IsConnected = false;
        mClient?.Close();
    }

    private static (string host, int port) ParseAddress(string address)
    {
        const int DEFAULT_PORT = 25565;

        int colon = address.LastIndexOf(':');
        if (colon < 0)
            return (address.Trim(), DEFAULT_PORT);

        string host = address[..colon].Trim();
        return (host, int.TryParse(address[(colon + 1)..].Trim(), out var p) ? p : DEFAULT_PORT);
    }
    
    public void Disconnect()
    {
        Fail("Disconnected");
    }
}