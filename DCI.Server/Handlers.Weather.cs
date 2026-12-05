
using DCI.Core;
using DCI.Net;

namespace DCI.Server;

public sealed partial class DCIServer
{
    private WeatherState mBroadcastWeather = WeatherState.Clear;

    private void TickWeather()
    {
        if (mPlayers.Count == 0)
            return;

        WeatherSystem.Tick(ActiveWorld);

        if (WeatherSystem.State == mBroadcastWeather)
            return;

        mBroadcastWeather = WeatherSystem.State;
        foreach (var p in mPlayers)
        {
            SendWeather(p);
        }
    }

    internal void SendWeather(ServerPlayer player) =>
        SendTo(player, PacketId.GameState, w =>
        {
            w.WriteByte(WeatherSystem.State switch
            {
                WeatherState.Thunder => 3,
                WeatherState.Rain => 1,
                _ => 2,
            });
            w.WriteByte(0);
        });

    internal void SendGameMode(ServerPlayer player) =>
        SendTo(player, PacketId.GameState, w =>
        {
            w.WriteByte(4);
            w.WriteByte((byte)(IsCreative ? 1 : 0));
        });
}
