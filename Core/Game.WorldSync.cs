
using DCI.BlockEntities;
using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Terrain.Voltite;

namespace DCI.Core;

public partial class Game
{
    private void OnMultiBlockChange(NetStream r)
    {
        int chunkX = r.ReadInt();
        int chunkZ = r.ReadInt();
        int count = r.ReadShort();

        var packed = new short[count];
        for (int i = 0; i < count; i++)
        {
            packed[i] = r.ReadShort();
        }

        var types = new byte[count];
        for (int i = 0; i < count; i++)
        {
            types[i] = r.ReadByte();
        }

        var metadata = new byte[count];
        for (int i = 0; i < count; i++)
        {
            metadata[i] = r.ReadByte();
        }

        for (int i = 0; i < count; i++)
        {
            int lx = (packed[i] >> 12) & 0xF;
            int lz = (packed[i] >> 8) & 0xF;
            int y = packed[i] & 0xFF;

            ReceiveBlockChange(chunkX * Chunk.WIDTH + lx, y, chunkZ * Chunk.DEPTH + lz,
                (BlockType)types[i], metadata[i]);
        }
    }

    /// <summary>Corrects clock drift; UpdateGameLogic also advances the time locally every frame so the sun stays smooth.</summary>
    private void OnTimeUpdate(NetStream r) => SetTimeOfDay(r.ReadLong() % 24000 / 24000f);

    private const float EFFECT_MAX_DISTANCE = 16f;

    private void OnSoundEffect(NetStream r)
    {
        var effect = (EffectId)r.ReadInt();
        int x = r.ReadInt();
        int y = r.ReadByte();
        int z = r.ReadInt();
        int data = r.ReadInt();

        var pos = new Vector3i(x, y, z);
        PlayWorldEffect(effect, pos, data);

        if (effect == EffectId.Lightning)
        {
            mWorld.AddEntity(LightningBoltEntity.Visual(new Vector3(pos.X + 0.5f, pos.Y, pos.Z + 0.5f)));
        }
    }

    private float VolumeByDistance(Vector3i pos)
    {
        if (mPlayer == null)
            return 0f;

        float distance = Vector3.Distance(pos.ToVector3(), mPlayer.Position);
        return Math.Clamp(1f - distance / EFFECT_MAX_DISTANCE, 0f, 1f);
    }

    private void OnUpdateHealth(NetStream r)
    {
        short health = r.ReadShort();

        if (mPlayer == null)
            return;

        if (health < mPlayer.Health)
        {
            AudioManager.PlayPlayerHurtSound();
        }

        mPlayer.Health = health;

        // Health 0 is the death signal, from any in world screen, not just Playing
        if (health <= 0 && (CurrentState is GameState.Playing or GameState.Paused or GameState.Sleeping
                || IsContainerState(CurrentState)))
        {
            Windows.Close();
            CurrentState = GameState.Died;
            SetCursorGrabbed(false);
        }
    }

    private void OnRespawn(NetStream r)
    {
        int dimension = r.ReadByte();

        if (mPlayer == null)
            return;

        bool wasDead = CurrentState == GameState.Died;

        if (dimension != mNetDimension)
        {
            // Respawning in the other dimension isn't a portal trip
            if (!wasDead)
            {
                PlayPortalSound("portal_travel", AudioManager.SfxVol);
            }
            SwitchNetworkDimension(dimension);
        }

        if (wasDead)
            mPlayer.Health = mPlayer.MaxHealth;

        if (wasDead && dimension == mNetDimension && CurrentState != GameState.Connecting)
        {
            CurrentState = GameState.Playing;
            SetCursorGrabbed(true);
        }
    }

    /// <summary>PlayerDigging status 4 drops one item, 3 the whole held stack; the position is ignored.</summary>
    private void SendDropHeld(bool wholeStack) =>
        mNetwork?.Send(PacketId.PlayerDigging, w =>
        {
            w.WriteByte(wholeStack ? (byte)3 : (byte)4);
            w.WriteInt(0);
            w.WriteByte(0);
            w.WriteInt(0);
            w.WriteByte(0);
        });

    private void SendUseItem()
    {
        var hit = mWorld.Raycast(mPlayer.Camera.Position, mPlayer.Camera.Front, includeFluids: true);
        bool hasBlock = hit.Type == RaycastHitType.Block;

        var clicked = hasBlock ? hit.BlockPos : default;
        byte face = hasBlock && hit.PlacePos is { } place ? FaceBetween(clicked, place) : (byte)255;

        mNetwork?.Send(PacketId.PlayerBlockPlacement, w =>
        {
            w.WriteInt(clicked.X);
            w.WriteByte(hasBlock ? (byte)clicked.Y : (byte)255);
            w.WriteInt(clicked.Z);
            w.WriteByte(face);
            w.WriteItem(null);
        });
    }

    private void SendAttack(int targetId)
    {
        NoteAttackForAchievements(targetId);
        mNetwork?.Send(PacketId.UseEntity, w =>
        {
            w.WriteInt(mNetwork.LocalEntityId);
            w.WriteInt(targetId);
            w.WriteByte(1); // 1 = attack, 0 = interact
        });
    }

    internal void RequestRespawn()
    {
        mPlayer.Score = 0;
        if (mNetwork != null)
        {
            mNetwork.Send(PacketId.Respawn, w => w.WriteByte(0));
            return;
        }

        if (mPlayer.Vehicle != null)
        {
            mPlayer.Dismount();
        }

        DimensionManager.ReturnToOverworld(mPlayer.WorldSpawn);
        mPlayer.Revive();
        mPlayer.ResetPosition(RespawnTarget());
        CurrentState = GameState.Playing;
        SetCursorGrabbed(true);
    }

    private void DropInventoryOnDeath()
    {
        var at = mPlayer.Position + new Vector3(0f, 1f, 0f);
        for (int i = 0; i < PlayerInventory.TOTAL_SLOTS; i++)
        {
            if (mInventory.GetSlot(i) is not { } stack)
                continue;

            mWorld.AddEntity(new DroppedItemEntity(at, stack) { PickupDelay = DroppedItemEntity.THROWN_PICKUP_DELAY });
            mInventory.SetSlot(i, null);
        }
    }

    private void OnEntityVelocity(NetStream r)
    {
        int entityId = r.ReadInt();
        float vx = r.ReadShort() / 800f;
        float vy = r.ReadShort() / 800f;
        float vz = r.ReadShort() / 800f;

        if (mPlayer != null && entityId == mNetwork?.LocalEntityId)
        {
            var v = mPlayer.Velocity / 2f + new Vector3(vx, 0f, vz);
            v.Y = MathF.Min(mPlayer.Velocity.Y / 2f + vy, vy);
            mPlayer.Velocity = v;
        }
    }

    private readonly Dictionary<int, Entity> mRemoteMobs = new();

    private void OnPickupSpawn(NetStream r)
    {
        int entityId = r.ReadInt();
        short itemId = r.ReadShort();
        byte count = r.ReadByte();
        r.ReadShort(); // durability
        var position = r.ReadFixedPos();
        r.ReadByte();
        r.ReadByte();
        r.ReadByte(); // rotation, pitch and roll, unused

        if (mRemoteMobs.ContainsKey(entityId) || DecodeHeld(itemId) is not { } stack)
            return;

        var drop = new DroppedItemEntity(position, stack.WithCount(count));
        drop.AssignNetworkId(entityId);
        drop.IsRemoteProxy = true;
        drop.NetTargetPosition = position;

        mRemoteMobs[entityId] = drop;
        mWorld.AddEntity(drop);
    }

    private void OnCollectItem(NetStream r)
    {
        int dropId = r.ReadInt();
        int collectorId = r.ReadInt();

        mRemoteMobs.TryGetValue(dropId, out var drop);
        var dropped = drop as DroppedItemEntity;

        Entity? collector = collectorId == mNetwork?.LocalEntityId ? mPlayer :
            mRemotePlayers.TryGetValue(collectorId, out var other) ? other : null;

        if (dropped != null && collector != null)
        {
            dropped.StartCollect(collector);
        }

        if (collectorId != mNetwork?.LocalEntityId)
            return;

        AudioManager.PlayPickupSound();

        if (dropped != null)
        {
            PickupNotifier.Raise(dropped.Stack);
        }
    }

    private void OnMobSpawn(NetStream r)
    {
        int entityId = r.ReadInt();
        byte type = r.ReadByte();
        var position = r.ReadFixedPos();
        float yaw = r.ReadAngle();
        r.ReadByte(); // pitch, unused since mobs don't pitch
        var metadata = r.ReadMetadata();

        if (mRemoteMobs.ContainsKey(entityId))
            return;

        if (CreateMob(type, position, metadata) is not { } mob)
            return;

        if (metadata.TryGetValue(EntityVariant.INDEX, out int variant))
        {
            EntityVariant.Apply(mob, variant);
        }

        mob.Yaw = float.DegreesToRadians(yaw); // the wire is degrees; mob rotation is radians

        // Render only: its own AI and physics would fight the server
        RegisterProxy(entityId, mob, position);
    }

    /// <summary>Spawns things that move but aren't alive (arrows, TNT, boats, carts...) as render only proxies; the server owns their motion.</summary>
    private void OnAddObject(NetStream r)
    {
        int entityId = r.ReadInt();
        byte type = r.ReadByte();
        var position = r.ReadFixedPos();
        int thrower = r.ReadInt();

        if (thrower > 0)
        {
            r.ReadShort();
            r.ReadShort();
            r.ReadShort(); // velocity tail, only sent with a thrower
        }

        int tntFuse = type == 50 ? r.ReadShort() : 0;

        if (mRemoteMobs.ContainsKey(entityId))
            return;

        // Whoever threw it, when the server said. Falls back to us, which is only ever wrong for the bobber's line.
        Entity owner = thrower > 0 && mRemotePlayers.TryGetValue(thrower, out var remoteOwner)
            ? remoteOwner
            : mPlayer;

        Entity? obj = type switch
        {
            1 => new BoatEntity(position),
            10 => new MinecartEntity(position),
            // Kind only, no Cargo: the server owns the chest contents
            11 => new MinecartEntity(position) { Kind = MinecartEntity.CartKind.Storage },
            12 => new MinecartEntity(position) { Kind = MinecartEntity.CartKind.Powered },
            61 => new SnowballEntity(owner),
            62 => new EggEntity(owner),
            63 => new FireballEntity(null, position, Vector3.UnitX),
            90 => new BobberEntity(owner),
            60 => new ArrowEntity(mPlayer, position, Vector3.UnitX),
            50 => new TntEntity(position, tntFuse),
            70 => new FallingBlockEntity(position, BlockType.Sand),
            71 => new FallingBlockEntity(position, BlockType.Gravel),
            _ => null,
        };

        if (obj == null)
            return;

        obj.Position = position;
        RegisterProxy(entityId, obj, position);

        // Our own line being out is what swaps the rod to its cast icon (the server owns the cast)
        if (obj is BobberEntity bobber && thrower == mNetwork?.LocalEntityId)
            mPlayer.ActiveBobber = bobber;
    }

    private void OnEntityPainting(NetStream r)
    {
        int entityId = r.ReadInt();
        string art = r.ReadString();
        var anchor = new Vector3i(r.ReadInt(), r.ReadInt(), r.ReadInt());
        byte facing = (byte)r.ReadInt();

        if (mRemoteMobs.ContainsKey(entityId))
            return;

        var painting = new PaintingEntity(anchor, facing, PaintingRegistry.GetByName(art));
        RegisterProxy(entityId, painting, painting.Position);
    }

    private void RegisterProxy(int entityId, Entity entity, Vector3 position)
    {
        entity.AssignNetworkId(entityId);
        entity.IsRemoteProxy = true;
        entity.NetTargetPosition = position;

        mRemoteMobs[entityId] = entity;
        mWorld.AddEntity(entity);
    }

    private static Entity? CreateMob(byte type, Vector3 position, Dictionary<int, int> metadata) => type switch
    {
        50 => new Stalker(position),
        51 => new Skeleton(position),
        52 => new Spider(position),
        54 => new Zombie(position),
        55 => new Slime(position, EntityVariant.SlimeSize(metadata)),
        56 => new Ghast(position),
        57 => new ZombiePigman(position),
        90 => new Pig(position),
        91 => new Sheep(position),
        92 => new Cow(position),
        93 => new Chicken(position),
        94 => new Squid(position),
        95 => new Wolf(position),
        _ => null,
    };

    private void OnEntityMetadata(NetStream r)
    {
        int entityId = r.ReadInt();
        var metadata = r.ReadMetadata();

        if (mRemoteMobs.TryGetValue(entityId, out var mob) &&
            metadata.TryGetValue(EntityVariant.INDEX, out int variant))
        {
            EntityVariant.Apply(mob, variant);
        }

        if (metadata.TryGetValue(EntityVariant.STUCK_ARROWS_INDEX, out int arrows))
        {
            if (entityId == mNetwork?.LocalEntityId)
            {
                mPlayer.StuckArrows = arrows;
            }
            else if (mRemotePlayers.TryGetValue(entityId, out var remote))
            {
                remote.StuckArrows = arrows;
            }
        }
    }

    private void RemoveRemoteMob(int entityId)
    {
        if (!mRemoteMobs.Remove(entityId, out var mob))
            return;

        if (mob.IsDying || mob is DroppedItemEntity { CollectedBy: not null })
            return;

        mWorld.RemoveEntity(mob);
    }

    private void OnUpdateSign(NetStream r)
    {
        int x = r.ReadInt();
        int y = r.ReadShort();
        int z = r.ReadInt();

        var sign = BlockEntityManager.GetOrCreateSign(new Vector3i(x, y, z));
        for (int i = 0; i < 4; i++)
        {
            sign.Lines[i] = r.ReadString();
        }
    }

    private void OnOpenSignEditor(NetStream r)
    {
        var pos = new Vector3i(r.ReadInt(), r.ReadInt(), r.ReadInt());
        ShowSignEditor(pos);
    }

    private void SendSignText(Vector3i pos, string[] lines)
    {
        mNetwork?.Send(PacketId.UpdateSign, w =>
        {
            w.WriteInt(pos.X);
            w.WriteShort((short)pos.Y);
            w.WriteInt(pos.Z);
            for (int i = 0; i < 4; i++)
            {
                w.WriteString(lines[i] ?? "");
            }
        });
    }

    private void SendAttach(int vehicleId) =>
        mNetwork?.Send(PacketId.AttachEntity, w =>
        {
            w.WriteInt(mNetwork.LocalEntityId);
            w.WriteInt(vehicleId);
        });

    private void OnAttachEntity(NetStream r)
    {
        int riderId = r.ReadInt();
        int vehicleId = r.ReadInt();

        if (riderId == mNetwork?.LocalEntityId && vehicleId < 0 && mPlayer.Vehicle != null)
        {
            mPlayer.Dismount();
        }
        else if (mRemotePlayers.TryGetValue(riderId, out var remote))
        {
            remote.IsRiding = vehicleId >= 0;
        }
    }

    private void OnLocalDismounted(Entity vehicle)
    {
        if (mNetwork == null)
            return;

        vehicle.IsRemoteProxy = true;
        vehicle.NetTargetPosition = vehicle.Position;
        SendAttach(-1);
    }

    /// <summary>Adopts the server's weather, since a connected client never ticks its own; the long duration stops it rerolling.</summary>
    private void OnGameState(NetStream r)
    {
        byte reason = r.ReadByte();
        byte gameMode = r.ReadByte();

        if (reason == GameStateReason.IN_BED)
        {
            // The packet has no position, but the clicked bed is still under the crosshair
            if (CurrentState == GameState.Playing && LookedAtBlock() is { } bed && mWorld.GetBlock(bed.X, bed.Y, bed.Z) == BlockType.Bed)
            {
                mPlayer.StartSleeping(mWorld, bed);
                EnterBedScreen();
            }
            else
            {
                LeaveBed();
            }
            return;
        }

        if (reason == GameStateReason.WOKEN)
        {
            mPlayer.WakeUp(mWorld);
            if (CurrentState == GameState.Sleeping)
            {
                ExitBedScreen();
            }
            return;
        }

        // Reason 4 is a game mode change, not weather, so it returns before the weather update
        if (reason == 4)
        {
            bool creative = gameMode == 1;
            if (creative != IsCreative)
            {
                IsCreative = creative;
                mChatScreen.AddMessage($"§eGame mode set to {(creative ? "Creative" : "Survival")}");
            }

            return;
        }

        var state = reason switch
        {
            1 => WeatherState.Rain,
            3 => WeatherState.Thunder,
            _ => WeatherState.Clear,
        };

        WeatherSystem.LoadState(state, TickSystem.TPS * 100_000);
    }


    public void PlayEffect(EffectId effect, Vector3i pos, int data) => PlayWorldEffect(effect, pos, data);

    public void OnPlayerPushed(Player player)
    {
    }

    private string[]? mCaveClips;

    public void PlayCaveSound(Vector3 position)
    {
        mCaveClips ??= Directory.Exists("Resources/Audio/Ambient")
            ? Directory.GetFiles("Resources/Audio/Ambient", "Cave*.ogg")
            : [];
        if(mCaveClips.Length == 0 || mPlayer == null)
            return;

        float distance = Vector3.Distance(position, mPlayer.Position);
        int volume = (int)(AudioManager.SfxVol * 0.7f * Math.Clamp(1f - distance / 16f, 0f, 1f));
        if(volume <= 0)
            return;

        string clip = mCaveClips[mGameRandom.Next(mCaveClips.Length)];
        AudioManager.PlayAudio(clip, volume, false, 0.8f + (float)mGameRandom.NextDouble() * 0.2f);
    }

    private bool mIsPortalTripPending;

    private Entity? FindMob(int id)
    {
        if (mRemoteMobs.TryGetValue(id, out var remote))
            return remote;

        if (mWorld == null)
            return null;

        foreach (var entity in mWorld.Entities)
        {
            if (entity.Id == id)
                return entity;
        }

        return null;
    }
}