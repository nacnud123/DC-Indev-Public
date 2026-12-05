
using DCI.Core;
using DCI.GameEntity;
using DCI.Net;
using DCI.Terrain;
using DCI.Terrain.Infinite;

namespace DCI.Server;

public sealed partial class DCIServer
{
    private const float MOB_TRACK_RANGE = 64f;
    private const float MOB_UNTRACK_MARGIN = 8f;

    private const float MOB_DESPAWN_RANGE = 160f;

    private void TickMobSpawning()
    {
        if (!mProps.SpawnMonsters || ActiveWorld.Players.Count == 0)
            return;

        mActive.Spawner ??= new MobSpawner(ActiveWorld, Random.Shared);
        mActive.Spawner.Tick();
        DespawnDistantMobs();
    }

    private void AdoptNewEntities()
    {
        foreach (var entity in ActiveWorld.Entities)
        {
            if (!entity.HasNetworkId)
            {
                entity.AssignNetworkId(Entity.AllocateId());
            }
        }
    }

    private void DespawnDistantMobs()
    {
        foreach (var mob in TrackableMobs().ToList())
        {
            if (mob is PaintingEntity or BoatEntity or MinecartEntity || mob is { CurrentAI: not null, CanDespawn: false })
                continue;

            // Only distance: one near a player whose chunk is still streaming in is frozen (World.TickEntities), not deleted, or saved mobs would vanish the moment someone logged in beside them
            bool nearSomeone = mPlayers.Any(p =>
                p.Dim == mActive.Id && (p.Position - mob.Position).Length() < MOB_DESPAWN_RANGE);

            if (nearSomeone)
                continue;

            // TrackMobsFor sends the DestroyEntity: it prunes any id that is no longer in range
            ActiveWorld.RemoveEntity(mob);
        }
    }

    private void TrackMobsFor(ServerPlayer player)
    {
        // Separate enter and leave ranges, so a mob on the boundary doesn't flicker in and out
        var tracked = TrackableMobs()
            .Where(e => (e.Position - player.Position).Length() < MathF.Max(MOB_TRACK_RANGE, e.SoundRange) +
                        (player.TrackedEntities.Contains(e.Id) ? MOB_UNTRACK_MARGIN : 0f))
            .ToDictionary(e => e.Id);

        foreach (var (id, entity) in tracked)
        {
            if (!player.TrackedEntities.Add(id))
                continue;

            SendSpawn(player, entity);
        }

        // Players are tracked by the login/spawn path, so only mob ids are pruned here
        foreach (var id in player.TrackedEntities.Where(id => !tracked.ContainsKey(id) && IsMobId(id)).ToList())
        {
            if (ActiveWorld.Entities.FirstOrDefault(e => e.Id == id) is { IsDying: true })
            {
                SendTo(player, PacketId.Animation, w =>
                {
                    w.WriteInt(id);
                    w.WriteByte(AnimationId.DEATH);
                });
            }
            SendTo(player, PacketId.DestroyEntity, w => w.WriteInt(id));
            player.TrackedEntities.Remove(id);
        }
    }

    /// <summary>Sends the spawn packet for an entity's kind: mob, object (arrows, TNT, boats...) or painting.</summary>
    private void SendSpawn(ServerPlayer player, Entity entity)
    {
        if (entity is PaintingEntity painting)
        {
            SendTo(player, PacketId.EntityPainting, w =>
            {
                w.WriteInt(painting.Id);
                w.WriteString(painting.Art.Name);
                w.WriteInt(painting.AnchorPos.X);
                w.WriteInt(painting.AnchorPos.Y);
                w.WriteInt(painting.AnchorPos.Z);
                w.WriteInt(painting.Facing);
            });

            return;
        }

        if (ObjectTypeIdOf(entity) is var objectType and not 0)
        {
            // Thrown things carry their thrower's id (a nonzero id adds three velocity shorts the client ignores)
            int thrower = entity is ThrownEntityBase thrown
                ? mPlayers.FirstOrDefault(p => p.Entity == thrown.Owner)?.EntityId ?? 0
                : 0;

            SendTo(player, PacketId.AddObject, w =>
            {
                w.WriteInt(entity.Id);
                w.WriteByte(objectType);
                w.WriteFixedPos(entity.Position);
                w.WriteInt(thrower);
                if (thrower > 0)
                {
                    w.WriteShort(0);
                    w.WriteShort(0);
                    w.WriteShort(0);
                }

                // Chain lit TNT runs a short fuse, which the client needs to flash and swell in time
                if (entity is TntEntity tnt)
                {
                    w.WriteShort((short)tnt.Fuse);
                }
            });

            return;
        }

        SendTo(player, PacketId.MobSpawn, w =>
        {
            w.WriteInt(entity.Id);
            w.WriteByte(MobTypeIdOf(entity));
            w.WriteFixedPos(entity.Position);
            w.WriteAngle(float.RadiansToDegrees(entity.Yaw));
            w.WriteByte(0); // pitch
            WriteVariantMetadata(w, entity);
        });
    }

    private static void WriteVariantMetadata(NetStream w, Entity entity)
    {
        if (EntityVariant.TryGet(entity, out byte variant))
        {
            w.WriteByte(EntityVariant.INDEX); // type 0 (byte) in the top three bits
            w.WriteByte(variant);
        }

        w.WriteByte(0x7F);
    }

    internal void BroadcastVariant(Entity entity)
    {
        foreach (var viewer in mPlayers.Where(p => p.TrackedEntities.Contains(entity.Id)))
        {
            SendTo(viewer, PacketId.EntityMetadata, w =>
            {
                w.WriteInt(entity.Id);
                WriteVariantMetadata(w, entity);
            });
        }
    }

    internal void BroadcastArmSwing(Entity entity)
    {
        foreach (var viewer in mPlayers.Where(p => p.TrackedEntities.Contains(entity.Id)))
        {
            SendTo(viewer, PacketId.Animation, w =>
            {
                w.WriteInt(entity.Id);
                w.WriteByte(AnimationId.SWING);
            });
        }
    }

    private void BroadcastEntityMovement()
    {
        foreach (var mob in TrackableMobs())
        {
            if (mob is PaintingEntity)
                continue;

            // The rider's own client is simulating the vehicle; echoing its position back would fight that
            SendMovement(mob, float.RadiansToDegrees(mob.Yaw),
                viewer => viewer.TrackedEntities.Contains(mob.Id) && viewer.RiddenVehicle != mob);
        }

        foreach (var drop in ActiveWorld.Entities.OfType<DroppedItemEntity>())
        {
            if (!drop.IsAlive)
                continue;

            var coord = ChunkCoord.FromWorldBlock((int)MathF.Floor(drop.Position.X),
                (int)MathF.Floor(drop.Position.Z));

            SendMovement(drop, 0f, viewer => viewer.Dim == mActive.Id && viewer.SentChunks.Contains(coord));
        }
    }

    /// <summary>Sends a relative step or an absolute resync; yaw is in degrees, and LastSentPosition advances by the quantised delta.</summary>
    internal void SendMovement(Entity entity, float yawDegrees, Func<ServerPlayer, bool> audience)
    {
        var delta = entity.Position - entity.LastSentPosition;
        entity.TicksSinceUpdate++;

        // Quantise first, so an entity resting less than 1/32 block off doesn't send empty moves forever
        sbyte dx = (sbyte)(delta.X * 32), dy = (sbyte)(delta.Y * 32), dz = (sbyte)(delta.Z * 32);
        bool moved = dx != 0 || dy != 0 || dz != 0;

        if (!moved && entity.TicksSinceUpdate < 20)
            return;

        bool small = moved && entity.TicksSinceUpdate < 20 &&
                     MathF.Abs(delta.X) < 3.9f && MathF.Abs(delta.Y) < 3.9f && MathF.Abs(delta.Z) < 3.9f;

        if (small)
        {
            foreach (var viewer in mPlayers.Where(audience))
            {
                SendTo(viewer, PacketId.EntityLookRelMove, w =>
                {
                    w.WriteInt(entity.Id);
                    w.WriteSByte(dx);
                    w.WriteSByte(dy);
                    w.WriteSByte(dz);
                    w.WriteAngle(yawDegrees);
                    w.WriteAngle(0f);
                });
            }

            // Advance by the delta actually sent, so the client's copy doesn't drift
            entity.LastSentPosition += new Vector3(dx, dy, dz) / 32f;
        }
        else
        {
            foreach (var viewer in mPlayers.Where(audience))
            {
                SendTo(viewer, PacketId.EntityTeleport, w =>
                {
                    w.WriteInt(entity.Id);
                    w.WriteFixedPos(entity.Position);
                    w.WriteAngle(yawDegrees);
                    w.WriteAngle(0f);
                });
            }

            entity.LastSentPosition = entity.Position;
        }

        entity.TicksSinceUpdate = 0;
    }

    private IEnumerable<Entity> TrackableMobs() =>
        ActiveWorld.Entities.Where(e => e.IsAlive && e is not Player && e is not DroppedItemEntity &&
                                   (MobTypeIdOf(e) != 0 || ObjectTypeIdOf(e) != 0 || e is PaintingEntity));

    internal static byte ObjectTypeIdOf(Entity entity) => entity switch
    {
        BoatEntity => 1,
        MinecartEntity m => m.Kind switch
        {
            MinecartEntity.CartKind.Storage => (byte)11,
            MinecartEntity.CartKind.Powered => (byte)12,
            _ => (byte)10,
        },
        ArrowEntity => 60,
        SnowballEntity => 61,
        EggEntity => 62,
        FireballEntity => 63,
        BobberEntity => 90,
        TntEntity => 50,
        FallingBlockEntity f => f.Block == BlockType.Gravel ? (byte)71 : (byte)70,
        _ => 0,
    };

    private bool IsMobId(int id) =>
        mPlayers.All(p => p.EntityId != id);

    /// <summary>Mob type ids; the client maps them back to a class, so both ends must agree.</summary>
    internal static byte MobTypeIdOf(Entity mob) => mob switch
    {
        Stalker => 50,
        Skeleton => 51,
        Spider => 52,
        Zombie => 54,
        Slime => 55,
        Ghast => 56,
        ZombiePigman => 57,
        Pig => 90,
        Sheep => 91,
        Cow => 92,
        Chicken => 93,
        Squid => 94,
        Wolf => 95,
        _ => 0,
    };
}