using System.Collections.Concurrent;
using System.Net.Sockets;
using DCI.Net;

namespace DCI.Server;

public class ServerConnection
{
    public readonly ConcurrentQueue<Packet> Inbox = new();
    public volatile bool IsConnected = true;
    public string? KickReason;

    public readonly long AcceptedAt = Environment.TickCount64;

    private readonly TcpClient mClient;
    private readonly NetStream mIn, mOut;

    /// <summary>Decouples Send from the socket: without this queue, a client that stopped reading would block the tick thread</summary>
    private readonly BlockingCollection<byte[]> mOutbox = new(new ConcurrentQueue<byte[]>());
    private long mPendingBytes;

    private const int MAX_INBOX = 1024;

    /// <summary>Bounds the outbox so a client that stopped reading gets dropped instead of exhausting server memory</summary>
    private const long MAX_PENDING_BYTES = 8 * 1024 * 1024;

    public ServerConnection(TcpClient client)
    {
        this.mClient = client;

        // Backstop for a peer reading slowly enough to stay under the byte cap: bounds a blocked write
        client.SendTimeout = 30_000;

        var stream = client.GetStream();

        // Buffered streams, one per direction, so each read or write isn't its own syscall
        mIn = new NetStream(new BufferedStream(stream, 8192));
        mOut = new NetStream(new BufferedStream(stream, 8192));

        // Captured now: RemoteEndPoint throws once the socket is closed, and the disconnect log needs it after that
        RemoteEndPoint = client.Client.RemoteEndPoint?.ToString();
    }

    public string? PendingName { get; set; }

    public string? RemoteEndPoint { get; }

    private volatile bool mHasStarted;

    public void Start()
    {
        mHasStarted = true;
        new Thread(ReadLoop) { IsBackground = true, Name = "NetRead" }.Start();
        new Thread(WriteLoop) { IsBackground = true, Name = "NetWrite" }.Start();
    }

    private void ReadLoop()
    {
        try
        {
            while (IsConnected)
            {
                if (Inbox.Count >= MAX_INBOX)
                {
                    Kick("Too many packets queued");
                    return;
                }

                Inbox.Enqueue(Packet.Read(mIn));
            }
        }
        catch (EndOfStreamException)
        {
            Kick("disconnect");
        }
        catch (IOException e) when (e.InnerException is SocketException)
        {
            Kick("disconnect");
        }
        catch (Exception e)
        {
            Kick(e.Message);
        }
        finally
        {
            IsConnected = false;
        }
    }

    /// <summary>The only thread writing the socket, so Send is safe to call from the tick loop</summary>
    private void WriteLoop()
    {
        try
        {
            foreach (var bytes in mOutbox.GetConsumingEnumerable())
            {
                mOut.WriteBytes(bytes);
                Interlocked.Add(ref mPendingBytes, -bytes.Length);

                // Flush only once caught up, so a tick's packets leave as a few segments, not one per packet
                if (mOutbox.Count == 0)
                {
                    mOut.Flush();
                }
            }

            mOut.Flush();
        }
        catch (Exception e)
        {
            Kick(e.Message);
        }
        finally
        {
            // Whoever gets here last closes the socket, after the kick packet (if any) went out or failed trying
            mClient.Close();
        }
    }

    public void Send(PacketId id, Action<NetStream> write)
    {
        if (!IsConnected)
            return;

        byte[] bytes;
        try
        {
            // Serialized on the caller's thread and queued for the writer, so a stalled peer can never stall the tick
            var buffer = new MemoryStream(64);
            var w = new NetStream(buffer);
            w.WritePacketId(id);
            write(w);
            w.Flush();
            bytes = buffer.ToArray();
        }
        catch (Exception e)
        {
            Kick(e.Message);
            return;
        }

        if (Interlocked.Read(ref mPendingBytes) + bytes.Length > MAX_PENDING_BYTES)
        {
            Kick("Client can't keep up");
            return;
        }

        Interlocked.Add(ref mPendingBytes, bytes.Length);
        Enqueue(bytes);
    }

    /// <summary>Adding after CompleteAdding throws; a connection being torn down concurrently can race that</summary>
    private void Enqueue(byte[] bytes)
    {
        try
        {
            mOutbox.Add(bytes);
        }
        catch (InvalidOperationException)
        {
        }
    }

    public void Kick(string reason)
    {
        if (!IsConnected)
            return;

        KickReason = reason;

        // Cleared before writing, so a failed write's Kick doesn't recurse
        IsConnected = false;

        try
        {
            var buffer = new MemoryStream(64);
            var w = new NetStream(buffer);
            w.WritePacketId(PacketId.DisconnectKick);
            w.WriteString(reason);
            w.Flush();

            if (mHasStarted)
            {
                Enqueue(buffer.ToArray());
            }
            else
            {
                // No writer thread yet (refused before Start)
                mOut.WriteBytes(buffer.ToArray());
                mOut.Flush();
            }
        }
        catch
        {
        }

        mOutbox.CompleteAdding();

        // If a writer thread is running, it closes the socket once it has drained the kick packet
        if (!mHasStarted)
        {
            mClient.Close();
        }
    }
}
