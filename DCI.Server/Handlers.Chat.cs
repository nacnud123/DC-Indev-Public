
using DCI.Net;

namespace DCI.Server;

public sealed partial class DCIServer
{
    private const int MAX_CHAT_LENGTH = 100;

    private void HandleChat(ServerPlayer player, string message)
    {
        if (message.Length > MAX_CHAT_LENGTH)
        {
            player.Connection.Kick("Chat message too long");
            return;
        }

        message = message.Trim();

        if (message.Length == 0)
            return;

        // Rejects the section sign and control characters, so a client can't fake colour codes or another player's name
        if (message.Any(c => c == '§' || c < ' ' || c == '\u007F'))
        {
            player.Connection.Kick("Illegal characters in chat");
            return;
        }

        if (message.StartsWith('/'))
        {
            RunCommand(player, message[1..]);
            return;
        }

        string line = $"<{player.Name}> {message}";
        mLog.Log(LogLevel.Chat, line);
        Broadcast(PacketId.ChatMessage, w => w.WriteString(line));
    }

    /// <summary>Runs a slash command; a null sender is the server console, which is always op. Errors use the red code.</summary>
    private void RunCommand(ServerPlayer? sender, string command)
    {
        var parts = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return;

        bool isOp = sender?.IsOp ?? true;

        void Reply(string text)
        {
            if (sender != null)
            {
                SendTo(sender, PacketId.ChatMessage, w => w.WriteString(text));
            }
            else
            {
                mLog.Log(LogLevel.Info, text);
            }
        }

        switch (parts[0].ToLowerInvariant())
        {
            case "help":
                Reply("Commands: help, list, me, tell" +
                      (isOp ? ", kick, ban, op, tp, dimension, time, gamemode, save-all, stop" : ""));
                break;

            case "list":
                Reply($"Connected players: {string.Join(", ", mPlayers.Select(p => p.Name))}");
                break;

            case "me" when parts.Length >= 2:
                Broadcast(PacketId.ChatMessage,
                    w => w.WriteString($"* {sender?.Name ?? "Server"} {string.Join(' ', parts[1..])}"));
                break;

            case "tell" when parts.Length >= 3:
            {
                var target = Find(parts[1]);
                if (target == null)
                {
                    Reply("§cThere's no player by that name online.");
                    break;
                }

                SendTo(target, PacketId.ChatMessage,
                    w => w.WriteString($"§7{sender?.Name ?? "Server"} whispers {string.Join(' ', parts[2..])}"));
                break;
            }

            case "kick" when isOp && parts.Length >= 2:
                Find(parts[1])?.Connection.Kick("You have been kicked from the game");
                Reply($"Kicked {parts[1]}");
                break;

            case "ban" when isOp && parts.Length >= 2:
                mProps.Ban(parts[1]);
                Find(parts[1])?.Connection.Kick("You are banned from this server!");
                Reply($"Banned {parts[1]}");
                break;

            case "op" when isOp && parts.Length >= 2:
                mProps.AddOp(parts[1]);
                if (Find(parts[1]) is { } opped) opped.IsOp = true;
                Reply($"Opped {parts[1]}");
                break;

            case "tp" when isOp && parts.Length >= 3:
            {
                var from = Find(parts[1]);
                var to = Find(parts[2]);
                if (from == null || to == null)
                {
                    Reply("§cThere's no player by that name online.");
                    break;
                }

                TeleportPlayer(from, to.Position, to.Dim);
                Reply($"Teleported {from.Name} to {to.Name}");
                break;
            }

            case "dimension" when isOp && parts.Length >= 3:
            {
                var who = Find(parts[1]);
                if (who == null || !int.TryParse(parts[2], out int dim) || dim is < 0 or > 1)
                {
                    Reply("§cUsage: /dimension <player> <0|1>");
                    break;
                }

                if (who.Dim == dim)
                {
                    Reply($"{who.Name} is already there.");
                    break;
                }

                TravelToDimension(who, dim);
                Reply($"Sent {who.Name} to the {mDims[dim].Name}");
                break;
            }

            case "time" when isOp && parts.Length >= 2:
                mWorldTime = parts[1] switch
                {
                    "day" => 0,
                    "night" => 13000,
                    _ => long.TryParse(parts[1], out var t) ? t : mWorldTime,
                };
                Broadcast(PacketId.TimeUpdate, w => w.WriteLong(mWorldTime));
                break;

            case "gamemode" when isOp:
            {
                bool creative = parts.Length >= 2
                    ? parts[1].ToLowerInvariant() switch
                    {
                        "1" or "creative" or "c" => true,
                        "0" or "survival" or "s" => false,
                        _ => !IsCreative,
                    }
                    : !IsCreative;

                IsCreative = creative;
                Broadcast(PacketId.GameState, w =>
                {
                    w.WriteByte(4); // ours: reason 4 = game mode changed (existing reasons are weather)
                    w.WriteByte((byte)(creative ? 1 : 0));
                });
                Broadcast(PacketId.ChatMessage,
                    w => w.WriteString($"§eGame mode set to {(creative ? "Creative" : "Survival")}"));
                break;
            }

            case "save-all" when isOp:
                SaveEverything();
                Reply("Save complete.");
                break;

            case "stop" when isOp:
                Shutdown();
                break;

            default:
                Reply("§cUnknown command. Type \"help\" for help.");
                break;
        }
    }

    private ServerPlayer? Find(string name) =>
        mPlayers.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
}
