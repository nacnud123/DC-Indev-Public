using System.Xml.Serialization;
using DCI.GameEntity;
using DCI.Items;
using DCI.Terrain;
using DCI.Net;
using DCI.Saving;

namespace DCI.Server;

[Serializable] public sealed class PlayerSaveData
{
    public string Name = "";
    public float X, Y, Z, Yaw, Pitch;
    public int Dimension;
    public int Health = 20;
    public bool IsOp;
    public List<SavedSlot> Inventory = new();
}

public sealed partial class DCIServer
{
    private string PlayerFilePath(string name) =>
        Path.Combine(mProps.LevelName, "players", $"{SanitiseName(name)}.xml");

    private static string SanitiseName(string name)
    {
        var cleaned = new string(name.Where(c => char.IsLetterOrDigit(c) || c is '_' or '-').ToArray());
        return cleaned.Length == 0 ? "player" : cleaned[..Math.Min(cleaned.Length, 32)];
    }

    private ServerPlayer CreateOrLoadPlayer(string username, ServerConnection conn)
    {
        var player = new ServerPlayer()
        {
            Name = username,
            Connection = conn,
            EntityId = Entity.AllocateId(),
            IsOp = mProps.IsOp(username),
            ViewDistanceChunks = mProps.ViewDistance,
        };

        string path = PlayerFilePath(username);

        if (File.Exists(path))
        {
            try
            {
                using var stream = new FileStream(path, FileMode.Open);
                var data = (PlayerSaveData)new XmlSerializer(typeof(PlayerSaveData)).Deserialize(stream)!;

                // Aspect ratio is unused on the server; 1 keeps the projection valid
                player.Entity = new Player(new Vector3(data.X, data.Y, data.Z), aspectRatio: 1f);
                player.Entity.Health = data.Health;
                player.Entity.AssignNetworkId(player.EntityId);
                player.Dim = data.Dimension is 1 ? 1 : 0;
                player.Yaw = data.Yaw;
                player.Pitch = data.Pitch;

                if (data.Inventory.Count > 0)
                {
                    player.Inventory.LoadFromSlots(data.Inventory);
                }

                AttachInventoryWindow(player);
                MarkAsProxy(player);
                return player;
            }
            catch (Exception e)
            {
                mLog.Log(LogLevel.Warning, $"Could not read {path}: {e.Message}. Starting fresh.");
            }
        }

        player.Entity = new Player(FindSafeSpawn(mSpawn), aspectRatio: 1f);
        player.Entity.AssignNetworkId(player.EntityId);
        GiveStarterKit(player);
        AttachInventoryWindow(player);
        MarkAsProxy(player);
        return player;
    }

    private static readonly ItemStack[] StarterKit =
    [
        ItemStack.FromBlock(BlockType.Wood, 16),
        ItemStack.FromBlock(BlockType.CobbleStone, 16),
        ItemStack.FromBlock(BlockType.Torch, 8),
    ];

    private static void GiveStarterKit(ServerPlayer player)
    {
        foreach (var stack in StarterKit)
        {
            player.Inventory.TryAdd(stack);
        }
    }

    private void MarkAsProxy(ServerPlayer player)
    {
        player.Entity.IsRemoteProxy = true;
        player.Entity.Name = player.Name;
        player.Entity.NetTargetPosition = player.Position;
        player.LastY = player.Position.Y;

        player.Entity.DamageHandler = amount => DamagePlayer(player, amount, "was slain by a monster");
        player.Entity.KnockBackHandler = source => Knockback(player.EntityId, player.Position, source);
    }

    private static void AttachInventoryWindow(ServerPlayer player) =>
        player.InventoryWindow = new WindowSession()
        {
            Id = 0,
            Kind = WindowKind.PlayerInventory,
            Viewer = player,
        };

    private PlayerSaveData SnapshotPlayer(ServerPlayer p) => new()
    {
        Name = p.Name,
        X = p.Position.X, Y = p.Position.Y, Z = p.Position.Z,
        Dimension = p.Dim,
        Yaw = p.Yaw, Pitch = p.Pitch,
        Health = p.Entity.Health,
        IsOp = p.IsOp,
        Inventory = p.Inventory.SaveToSlots(),
    };
    
    private void WritePlayerFile(PlayerSaveData data)
    {
        string path = PlayerFilePath(data.Name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // Write then rename, so a crash mid write leaves the old file intact
        string tmp = path + ".tmp";
        using (var stream = new FileStream(tmp, FileMode.Create))
        {
            new XmlSerializer(typeof(PlayerSaveData)).Serialize(stream, data);
        }
        File.Move(tmp, path, overwrite: true);
    }

    private void SavePlayer(ServerPlayer p) => WritePlayerFile(SnapshotPlayer(p));
}