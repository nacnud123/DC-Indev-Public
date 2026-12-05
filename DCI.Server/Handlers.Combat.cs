
using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.Server;

public sealed partial class DCIServer
{
    private const int HURT_COOLDOWN_TICKS = 10;
    private const float FALL_SAFE_BLOCKS = 3f;
    private const float REACH = 6f;

    private const int BREATH_MAX_TICKS = (int)(Player.BREATH_MAX * TickSystem.TPS);
    private const int LAVA_FIRE_TICKS = 15 * TickSystem.TPS;
    private const int STANDING_FIRE_TICKS = 8 * TickSystem.TPS;

    private int mPeacefulHealTicks;

    private void TickPeacefulHeal()
    {
        if (Difficulty != Difficulty.Peaceful || ++mPeacefulHealTicks < TickSystem.TPS)
            return;

        mPeacefulHealTicks = 0;
        foreach (var p in mPlayers)
        {
            if (p.IsDead || p.Entity.Health >= p.Entity.MaxHealth)
                continue;

            p.Entity.Health++;
            SendTo(p, PacketId.UpdateHealth, w => w.WriteShort((short)p.Entity.Health));
        }
    }

    internal bool DamagePlayer(ServerPlayer player, int amount, string deathMessage)
    {
        if (player.IsDead || amount <= 0 || player.HurtCooldownTicks > 0)
            return false;

        // This player's own inventory, since the server's GameContext inventory belongs to no one
        int actual = player.Entity.ApplyArmor(player.Inventory, amount);
        player.HurtCooldownTicks = HURT_COOLDOWN_TICKS;
        if (actual == 0)
        {
            SendInventory(player);
            return true;
        }

        player.Entity.Health = Math.Max(0, player.Entity.Health - actual);
        WakePlayer(player);

        SendTo(player, PacketId.UpdateHealth, w => w.WriteShort((short)player.Entity.Health));
        SendInventory(player);

        BroadcastExcept(player, PacketId.Animation, w =>
        {
            w.WriteInt(player.EntityId);
            w.WriteByte(2);
        });

        if (player.Entity.Health > 0)
            return true;

        KillPlayer(player, deathMessage);
        return true;
    }

    private void KillPlayer(ServerPlayer player, string deathMessage)
    {
        player.IsDead = true;
        player.Entity.ClearStuckArrows();
        player.SleepingSinceTick = ServerPlayer.NOT_SLEEPING;
        ReleaseVehicle(player);
        mLog.Log(LogLevel.Info, $"{player.Name} {deathMessage}");
        Broadcast(PacketId.ChatMessage, w => w.WriteString($"{player.Name} {deathMessage}"));

        for (int i = 0; i < PlayerInventory.TOTAL_SLOTS; i++)
        {
            if (player.Inventory.GetSlot(i) is not { } stack)
                continue;

            SpawnDrop(player.Position + new Vector3(0f, 1f, 0f), stack, null, pickupDelay: DroppedItemEntity.THROWN_PICKUP_DELAY);
            player.Inventory.SetSlot(i, null);
        }

        if (player.Cursor is { } held)
        {
            SpawnDrop(player.Position + new Vector3(0f, 1f, 0f), held, null, pickupDelay: DroppedItemEntity.THROWN_PICKUP_DELAY);
            player.Cursor = null;
        }

        CloseAllWindows(player);
        SendInventory(player);

        // Health 0 tells the client to show its death screen
        SendTo(player, PacketId.UpdateHealth, w => w.WriteShort(0));
    }

    /// <summary>The client pressed Respawn on the death screen.</summary>
    private void HandleRespawn(ServerPlayer player, NetStream r)
    {
        r.ReadByte(); // dimension, ignored

        if (!player.IsDead)
            return; // ignore spurious respawns

        player.IsDead = false;
        player.Entity.ClearStuckArrows();
        player.Entity.Health = player.Entity.MaxHealth;
        player.HurtCooldownTicks = HURT_COOLDOWN_TICKS;
        player.FallDistance = 0f;
        player.ResetEnvironment(BREATH_MAX_TICKS);

        var spawn = RespawnPointFor(player);

        if (player.Dim != 0)
        {
            MovePlayerToDimension(player, 0, spawn);
            SendTo(player, PacketId.UpdateHealth, w => w.WriteShort((short)player.Entity.Health));
            return;
        }

        player.Position = spawn;
        player.Entity.NetTargetPosition = spawn;
        player.LastY = spawn.Y;

        // A respawn is a teleport for the movement checks
        player.LastGoodPosition = spawn;
        player.HasMoved = false;

        SendTo(player, PacketId.Respawn, w => w.WriteByte(0));
        SendTo(player, PacketId.UpdateHealth, w => w.WriteShort((short)player.Entity.Health));
        SendTo(player, PacketId.PlayerPositionLook, w => WritePositionLook(w, player));

        // They've moved, so their chunks and tracked entities are resent from scratch
        player.SentChunks.Clear();
        player.TrackedEntities.Clear();

        BroadcastExcept(player, PacketId.EntityTeleport, w =>
        {
            w.WriteInt(player.EntityId);
            w.WriteFixedPos(player.Position);
            w.WriteAngle(player.Yaw);
            w.WriteAngle(player.Pitch);
        });
    }

    /// <summary>Fall damage from position updates, since the player entity here is a proxy with no physics.</summary>
    private void CheckFallDamage(ServerPlayer player)
    {
        if (player.IsDead)
        {
            player.LastY = player.Position.Y;
            return;
        }

        float dy = player.Position.Y - player.LastY;
        player.LastY = player.Position.Y;

        if (IsInFluid(player))
        {
            player.FallDistance = 0f;
            return;
        }

        if (dy < -0.08f)
        {
            player.FallDistance += -dy;
            return;
        }

        if (dy > 0.08f || player.FallDistance <= 0f)
        {
            player.FallDistance = 0f;
            return;
        }

        float distance = player.FallDistance;
        player.FallDistance = 0f;

        int damage = (int)MathF.Ceiling(distance - FALL_SAFE_BLOCKS);
        if (damage > 0)
        {
            DamagePlayer(player, damage, "fell from a high place");
        }
    }

    private bool IsInFluid(ServerPlayer player) =>
        BlockFluid.ContainsPoint(ActiveWorld, BlockType.Water, player.Position) ||
        BlockFluid.ContainsPoint(ActiveWorld, BlockType.Lava, player.Position);

    /// <summary>Drowning, lava and burning; the client skips these when the server owns health.</summary>
    private void TickEnvironmentalDamage(ServerPlayer player)
    {
        if (player.IsDead)
            return;

        bool inWater = BlockFluid.ContainsPoint(ActiveWorld, BlockType.Water, player.Position);
        bool inLava = BlockFluid.ContainsPoint(ActiveWorld, BlockType.Lava, player.Position);

        var eye = player.Position with { Y = player.Position.Y + player.Entity.EyeHeight };
        bool submerged = BlockFluid.ContainsPoint(ActiveWorld, BlockType.Water, eye);

        if (submerged)
        {
            if (player.BreathTicks > 0)
            {
                player.BreathTicks--;
            }
            else if (--player.DrownCooldownTicks <= 0)
            {
                player.DrownCooldownTicks = TickSystem.TPS;
                DamagePlayer(player, 2, "drowned");
            }
        }
        else
        {
            player.BreathTicks = Math.Min(BREATH_MAX_TICKS, player.BreathTicks + 2);
            player.DrownCooldownTicks = TickSystem.TPS;
        }

        if (inLava)
        {
            if (--player.LavaCooldownTicks <= 0)
            {
                player.LavaCooldownTicks = TickSystem.TPS / 2;
                DamagePlayer(player, 2, "tried to swim in lava");
            }

            // Refreshed every tick rather than set on entry, so climbing out still leaves you alight
            player.FireTicks = LAVA_FIRE_TICKS;
        }
        else
        {
            player.LavaCooldownTicks = 0;
        }

        var foot = new Vector3i((int)MathF.Floor(player.Position.X),
            (int)MathF.Floor(player.Position.Y),
            (int)MathF.Floor(player.Position.Z));

        if (ActiveWorld.GetBlock(foot.X, foot.Y, foot.Z) == BlockType.Fire)
            player.FireTicks = Math.Max(player.FireTicks, STANDING_FIRE_TICKS);

        if (inWater)
            player.FireTicks = 0;

        if (player.FireTicks > 0)
        {
            player.FireTicks--;
            if (--player.BurnCooldownTicks <= 0)
            {
                player.BurnCooldownTicks = TickSystem.TPS;
                DamagePlayer(player, 1, "burned to death");
            }
        }
        else
        {
            player.BurnCooldownTicks = 0;
        }
    }

    /// <summary>PvP: the server checks reach and applies the damage itself.</summary>
    private void HandleUseEntity(ServerPlayer attacker, NetStream r)
    {
        r.ReadInt(); // the attacker id the client claims; we know who sent it
        int targetId = r.ReadInt();
        bool leftClick = r.ReadByte() != 0;

        if (attacker.IsDead)
            return;

        if (!leftClick)
        {
            HandleInteract(attacker, targetId);
            return;
        }

        var held = attacker.Inventory.GetSlot(PlayerInventory.HOTBAR_START +
                                              Math.Clamp((int)attacker.HeldSlot, 0, PlayerInventory.HOTBAR_SLOTS - 1));

        int damage = held is { IsBlock: false } item ? ItemRegistry.Get(item.Item).AttackDamage : 1;

        var targetPlayer = mPlayers.FirstOrDefault(p => p.EntityId == targetId && p.Dim == attacker.Dim);
        if (targetPlayer != null)
        {
            if (!mProps.IsPvpEnabled || targetPlayer == attacker || targetPlayer.IsDead)
                return;

            if ((targetPlayer.Position - attacker.Position).Length() > REACH)
                return;

            if (DamagePlayer(targetPlayer, damage, $"was slain by {attacker.Name}"))
            {
                Knockback(targetPlayer.EntityId, targetPlayer.Position, attacker.Position);
            }
            return;
        }

        var mob = ActiveWorld.Entities.FirstOrDefault(e => e.Id == targetId && e is not Player);
        if (mob == null || !mob.IsAlive || (mob.Position - attacker.Position).Length() > REACH)
            return;

        // The server's mob takes the knockback itself; its movement packets carry it to every client
        bool landed = mob.AttackFrom(attacker.Position, damage, attacker.Entity);

        if (landed && mob.IsAlive)
        {
            Broadcast(PacketId.Animation, w =>
            {
                w.WriteInt(mob.Id);
                w.WriteByte(AnimationId.HURT);
            });
        }

        if (!mob.IsAlive)
        {
            Broadcast(PacketId.Animation, w =>
            {
                w.WriteInt(mob.Id);
                w.WriteByte(AnimationId.DEATH);
            });
            Broadcast(PacketId.DestroyEntity, w => w.WriteInt(mob.Id));
        }
    }

    internal void Knockback(int entityId, Vector3 target, Vector3 source)
    {
        var away = target - source;
        away.Y = 0f;

        if (away.LengthSquared() < 0.0001f)
            away = new Vector3(0f, 0f, 1f);

        var push = Vector3.Normalize(away) * 8f;

        Broadcast(PacketId.EntityVelocity, w =>
        {
            w.WriteInt(entityId);
            w.WriteShort((short)(push.X * 800)); // blocks/second * 800; the client divides it back
            w.WriteShort(6400);
            w.WriteShort((short)(push.Z * 800));
        });
    }
}