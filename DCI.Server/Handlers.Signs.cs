
using DCI.BlockEntities;
using DCI.Net;
using DCI.Terrain;
using DCI.Terrain.Infinite;

namespace DCI.Server;

public sealed partial class DCIServer
{
    private const int SIGN_LINE_MAX = 15;

    private void HandleUpdateSign(ServerPlayer player, NetStream r)
    {
        int x = r.ReadInt();
        int y = r.ReadShort();
        int z = r.ReadInt();
        var lines = new string[4];
        for (int i = 0; i < 4; i++)
        {
            lines[i] = r.ReadString();
        }

        var pos = new Vector3i(x, y, z);
        var block = ActiveWorld.GetBlock(pos);
        if (block is not (BlockType.Sign or BlockType.WallSign) || !InReach(player, pos))
            return;

        var sign = BlockEntityManager.GetOrCreateSign(pos);
        for (int i = 0; i < 4; i++)
        {
            // Same limit the editor enforces; a modified client shouldn't get to write a novel on a sign
            string line = lines[i] ?? "";
            sign.Lines[i] = line.Length > SIGN_LINE_MAX ? line[..SIGN_LINE_MAX] : line;
        }

        ActiveWorld.SetChunkAsModified(x, y, z);

        foreach (var viewer in ViewersOf(pos))
        {
            SendSign(viewer, sign);
        }
    }

    private void SendSign(ServerPlayer player, SignData sign) =>
        SendTo(player, PacketId.UpdateSign, w =>
        {
            w.WriteInt(sign.Position.X);
            w.WriteShort((short)sign.Position.Y);
            w.WriteInt(sign.Position.Z);
            for (int i = 0; i < 4; i++)
            {
                w.WriteString(sign.Lines[i] ?? "");
            }
        });

    private void SendSignsInChunk(ServerPlayer player, ChunkCoord coord)
    {
        foreach (var sign in BlockEntityManager.AllSigns.ToList())
        {
            if (ChunkCoord.FromWorldBlock(sign.Position.X, sign.Position.Z).Equals(coord))
            {
                SendSign(player, sign);
            }
        }
    }
}
