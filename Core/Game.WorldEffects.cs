using DCI.GameEntity;
using DCI.Items;
using DCI.Net;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Terrain.Voltite;

namespace DCI.Core;

public partial class Game
{
    private const int LAVA_BUBBLE_GAP_TICKS = 20 * TickSystem.TPS;
    private long mNextLavaBubbleTick;

    private const int WATER_FLOW_MIN_GAP_TICKS = 2 * TickSystem.TPS, WATER_FLOW_MAX_GAP_TICKS = 4 * TickSystem.TPS;
    private const int WATER_FLOW_CLIPS = 4;
    private long mNextWaterFlowTick;

    private const int PORTAL_HUM_GAP_TICKS = (int)(6.25f * TickSystem.TPS);
    private long mNextPortalHumTick;

    private static readonly string[] NoteInstruments = ["harp", "bassdrum", "snare", "click", "bass"];

    private void PlayPortalSound(string name, int vol) =>
        AudioManager.PlayAudio($"Resources/Audio/Portal/{name}.ogg", vol, false,
            0.8f + (float)mGameRandom.NextDouble() * 0.4f);

    private void PlayWorldEffect(EffectId effect, Vector3i pos, int data)
    {
        AudioManager.SoundOrigin = new Vector3(pos.X + 0.5f, pos.Y + 0.5f, pos.Z + 0.5f);
        // The same straight line fade VolumeByDistance gives them, so it carries on as the listener moves
        AudioManager.SoundOriginRange = EFFECT_MAX_DISTANCE;
        try
        {
            RunWorldEffect(effect, pos, data);
        }
        finally
        {
            AudioManager.SoundOrigin = null;
            AudioManager.SoundOriginRange = null;
        }
    }

    private void RunWorldEffect(EffectId effect, Vector3i pos, int data)
    {
        float volume = VolumeByDistance(pos);
        if (volume < -0f)
            return;

        int vol = (int)(AudioManager.SfxVol * volume);

        switch (effect)
        {
            case EffectId.ItemBreak:
                ShowItemBreak(pos, data, volume);
                break;
            case EffectId.ThrownBurst:
            {
                var at = pos.ToVector3() + new Vector3(data & 0x7F, (data >> 7) & 0x7F, (data >> 14) & 0x7F) / 128f;
                ParticleSystem.SpawnItemBreakParticles(at, ItemStack.FromItem((ItemType)(data >> 21)));
                break;
            }
            case EffectId.BlockBreak:
            {
                var block = (BlockType)(data & 0xFF);
                ParticleSystem.SpawnBlockBreakParticles(pos.ToVector3(), block, (byte)(data >> 8));
                AudioManager.PlayBlockBreakSound(BlockRegistry.GetBlockBreakMaterial(block), volume);
                break;
            }
            case EffectId.Splash:
            {
                float surfaceY = pos.Y + (mWorld.GetBlock(pos.X, pos.Y, pos.Z) == BlockType.Water
                    ? BlockFluid.SurfaceHeight(mWorld.GetMetadata(pos.X, pos.Y, pos.Z)) : 1f);
                ParticleSystem.SpawnWaterEntrySplash(pos.ToVector3() + new Vector3(0.5f, 0f, 0.5f), 0.25f, surfaceY);
                AudioManager.PlayBlockContactSound(BlockBreakMaterial.Water, vol);
                break;
            }
            case EffectId.PistonOut:
                AnimatePistonOut(pos, data, vol);
                break;
            case EffectId.PistonIn:
                AnimatePistonIn(pos, data, vol);
                break;
            case EffectId.Extinguish:
                AudioManager.PlayAudio("Resources/Audio/SteamHiss.ogg", vol);
                break;
            case EffectId.ItemFizz:
                AudioManager.PlayAudio("Resources/Audio/SteamHiss.ogg", (int)(vol * 0.4f), false,
                    2f + (float)mGameRandom.NextDouble() * 0.4f);
                break;
            case EffectId.Evaporate:
                ShowEvaporate(pos, vol);
                break;
            case EffectId.Ignite:
                AudioManager.PlayAudio("Resources/Audio/FlintAndSteel.ogg", vol);
                break;
            case EffectId.Throw:
                AudioManager.PlayAudio("Resources/Audio/Bow/BowRelease.ogg", vol / 2, false,
                    0.4f / ((float)mGameRandom.NextDouble() * 0.4f + 0.8f));
                break;
            case EffectId.PortalHum:
                PlayPortalHum(vol);
                break;
            case EffectId.PortalCreate:
                PlayPortalSound("portal_create", vol);
                break;
            case EffectId.FireCrackle:
                if (vol > 0)
                {
                    AudioManager.PlayAudio("Resources/Audio/fire.ogg", vol, false,
                        0.3f + (float)mGameRandom.NextDouble() * 0.7f);
                }

                break;
            case EffectId.ChestSound:
                AudioManager.PlayAudio(data != 0 ? "Resources/Audio/DoorOpen.ogg" : "Resources/Audio/DoorClose.ogg",
                    vol);
                break;
            case EffectId.DoorToggle:
                AudioManager.PlayAudio(data != 0 ? "Resources/Audio/DoorOpen.ogg" : "Resources/Audio/DoorClose.ogg",
                    vol);
                break;
            case EffectId.WaterFlow:
                PlayWaterFlow(vol);
                break;
            case EffectId.LavaBubble:
                PlayLavaBubble(vol);
                break;
            case EffectId.NoteBlock:
                PlayNote(pos, data, vol);
                break;
            case EffectId.ExplosionPuffs:
                ParticleSystem.SpawnExplosionPuffs(pos.ToVector3() + new Vector3(0.5f), data);
                break;
            case EffectId.TameResult:
                ParticleSystem.SpawnTameParticles(pos.ToVector3() + new Vector3(0.5f, 0f, 0.5f), data == 1);
                break;
            case EffectId.PlayRecord:
                PlayOrStopRecord(pos, data, volume);
                break;
            case EffectId.MobSound:
                if (mPlayer != null && FindMob(data >> Entity.SOUND_KIND_BITS) is { } mob)
                {
                    mob.PlayMobSoundFor(data & ((1 << Entity.SOUND_KIND_BITS) - 1), mPlayer.Camera.Position);
                }

                break;
        }
    }

    private void ShowItemBreak(Vector3i pos, int data, float volume)
    {
        var broken = ItemStack.FromItem((ItemType)data);
        var center = new Vector3(pos.X + 0.5f, pos.Y + 0.5f, pos.Z + 0.5f);

        // Our own, seen in first person: burst in front of the view rather than inside our head
        var cam = mPlayer.Camera;
        if (!cam.IsThirdPerson && Vector3.Distance(center, cam.Position) < 1.5f)
            center = cam.Position + cam.Front * 0.6f - new Vector3(0f, 0.25f, 0f);

        ParticleSystem.SpawnItemBreakParticles(center, broken);
        AudioManager.PlayItemBreakSound(volume);
    }

    private void AnimatePistonOut(Vector3i pos, int data, int vol)
    {
        AudioManager.PlayAudio("Resources/Audio/Piston/Out.ogg", vol);

        int facing = data & 7, count = (data >> 3) & 15;
        var dir = Directions.All[Math.Clamp(facing, 0, 5)];

        bool sticky = mWorld.GetBlock(pos.X, pos.Y, pos.Z) == BlockType.StickyPiston;
        mWorld.AddEntity(SlidingBlockEntity.Arm(mWorld, pos, facing, sticky, extending: true));

        var from = Directions.Offset(pos, dir);
        for (int i = 0; i < count; i++)
        {
            var to = Directions.Offset(from, dir);
            mWorld.AddEntity(new SlidingBlockEntity(mWorld, from, to));
            from = to;
        }
    }

    private void AnimatePistonIn(Vector3i pos, int data, int vol)
    {
        AudioManager.PlayAudio("Resources/Audio/Piston/In.ogg", vol);

        bool sticky = mWorld.GetBlock(pos.X, pos.Y, pos.Z) == BlockType.StickyPiston;
        mWorld.AddEntity(SlidingBlockEntity.Arm(mWorld, pos, data & 7, sticky, extending: false));

        if ((data & (1 << 7)) != 0)
        {
            var dir = Directions.All[Math.Clamp(data & 7, 0, 5)];
            var head = Directions.Offset(pos, dir);
            mWorld.AddEntity(new SlidingBlockEntity(mWorld, Directions.Offset(head, dir), head));
        }
    }

    private void ShowEvaporate(Vector3i pos, int vol)
    {
        AudioManager.PlayAudio("Resources/Audio/SteamHiss.ogg", vol / 2, false,
            2.6f + (float)(mGameRandom.NextDouble() - mGameRandom.NextDouble()) * 0.8f);
        for (int i = 0; i < 8; i++)
        {
            ParticleSystem.SpawnSmokeParticle(pos.ToVector3() + new Vector3((float)mGameRandom.NextDouble(),
                (float)mGameRandom.NextDouble(), (float)mGameRandom.NextDouble()));
        }
    }

    private void PlayPortalHum(int vol)
    {
        if (vol <= 0 || mGameTicks < mNextPortalHumTick)
            return;

        mNextPortalHumTick = mGameTicks + PORTAL_HUM_GAP_TICKS;
        PlayPortalSound($"portal_ambient{mGameRandom.Next(1, 4)}", vol);
    }

    private void PlayWaterFlow(int vol)
    {
        if (vol <= 0 || mGameTicks < mNextWaterFlowTick)
            return;

        mNextWaterFlowTick = mGameTicks + mGameRandom.Next(WATER_FLOW_MIN_GAP_TICKS, WATER_FLOW_MAX_GAP_TICKS + 1);
        // 0.75 to 1 volume and 0.75 to 1.25 pitch; a low pitch stretches the clip, so the range stays narrow
        int flowVol = (int)(vol * (0.75f + (float)mGameRandom.NextDouble() * 0.25f));
        AudioManager.PlayAudio($"Resources/Audio/Liquid/Water{mGameRandom.Next(1, WATER_FLOW_CLIPS + 1)}.ogg",
            flowVol, false, 0.75f + (float)mGameRandom.NextDouble() * 0.5f);
    }

    private void PlayLavaBubble(int vol)
    {
        if (vol <= 0 || mGameTicks < mNextLavaBubbleTick)
            return;

        mNextLavaBubbleTick = mGameTicks + LAVA_BUBBLE_GAP_TICKS;
        AudioManager.PlayAudio("Resources/Audio/lava_bubble.ogg", vol / 2);
    }

    private void PlayNote(Vector3i pos, int data, int vol)
    {
        int note = data & 0xFF, instrument = data >> 8;
        float pitch = MathF.Pow(2f, (note - 12) / 12f);

        AudioManager.PlayAudio($"Resources/Audio/Notes/{NoteInstruments[Math.Clamp(instrument, 0, 4)]}.ogg", vol, false,
            pitch);
        ParticleSystem.SpawnNoteParticle(pos.ToVector3(), note);
    }

    private void PlayOrStopRecord(Vector3i pos, int data, float volume)
    {
        if (data == 0)
        {
            AudioManager.StopRecord(pos);
            return;
        }

        AudioManager.PlayRecord(pos, $"Resources/Audio/Records/{data}.ogg");
        if (volume > 0f)
        {
            mHudScreen.ShowNowPlaying(data);
        }
    }
}