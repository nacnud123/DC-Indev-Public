using SFML.Audio;
using System;
using System.Collections.Generic;
using DCI.Core;
using DCI.Terrain;

namespace DCI.Audio
{
    /// <summary>Thin wrapper around SFML.Audio for playing sound effects and looping background music.</summary>
    public class AudioManager : IDisposable, IAudioManager
    {
        /// <summary>One SoundBuffer per unique file path ever played (never evicted)</summary>
        private Dictionary<string, SoundBuffer> mSoundBuffers;
        private List<Sound> mActiveSounds;
        /// <summary>Jukebox records by block position, so each can be stopped on its own and several can play at once</summary>
        private readonly Dictionary<Vector3i, Sound> mPlayingRecords = new();
        private bool mIsDisposed = false;

        public int SfxVol { get; set; }
        public int MusicVol { get; set; }

        private Music? mBackgroundMusic;

        private const string MENU_MUSIC = "Resources/Audio/MainMenu.ogg";
        private Music? mMenuMusic;
        private bool mHasMenuMusicFailed;

        private const float MUSIC_GAP_MIN_SECONDS = 250f;
        private const float MUSIC_GAP_MAX_SECONDS = 600f;
        private readonly Random mMusicRandom = new();
        private readonly Random mRandom = new();
        private float mMusicGapRemaining;
        private bool mIsMusicEnabled;

        private const float RECORD_MAX_DISTANCE = 64f;
        private const float MUSIC_DUCK_SPEED = 0.5f;
        private float mMusicDuck = 1f;

        public Vector3 ListenerPosition { get; set; }

        public Vector3 ListenerRight { get; set; } = Vector3.UnitX;

        public Vector3? SoundOrigin { get; set; }

        public float? SoundOriginRange { get; set; }

        /// <summary>A playing sound with a place in the world: its pan, and its volume when the fade is known, follow the listener every frame</summary>
        private sealed class Positioned
        {
            public required Vector3 Origin;
            public float? FullVolume;
            public float Range;
        }

        private readonly Dictionary<Sound, Positioned> mPositioned = new();

        private const float MIN_START_FADE = 0.05f;

        private const float PAN_STRENGTH = 0.7f;

        public event Action<MusicTrack>? MusicStarted;

        private readonly List<MusicTrack> mMusic =
        [
            new("Resources/Audio/Music/Blizzard.ogg", "A Blizzard For Two", "Tsorthan Grove"),
            new("Resources/Audio/Music/Space.ogg", "Safe Space", "Tsorthan Grove"),
            new("Resources/Audio/Music/Forest.ogg", "A Trot Through the Forest", "Dubruielcomposition"),
            new("Resources/Audio/Music/Clouds.ogg", "Flying Through the Clouds", "Dubruielcomposition"),
            new("Resources/Audio/Music/Crickets.ogg", "Crickets", "SpringySpringo"),
            new("Resources/Audio/Music/Pond.ogg", "Pond", "Dubruielcomposition"),
            new("Resources/Audio/Music/Floating.ogg", "Floating Clouds", "aroldv"),
        ];

        public AudioManager()
        {
            mSoundBuffers = new Dictionary<string, SoundBuffer>();
            mActiveSounds = new List<Sound>();
            Console.WriteLine("SFML Audio initialized");
        }

        public void PlayBackgroundMusic()
        {
            if (mIsDisposed || mIsMusicEnabled)
                return;

            mIsMusicEnabled = true;
            StartMusicTrack();
        }

        private float RollMusicGap() =>
            MUSIC_GAP_MIN_SECONDS + (float)mMusicRandom.NextDouble() * (MUSIC_GAP_MAX_SECONDS - MUSIC_GAP_MIN_SECONDS);

        public void TickMusic(float deltaTime)
        {
            if (mIsDisposed)
                return;

            float loudestRecord = UpdateRecords();
            float targetDuck = 1f - loudestRecord;
            mMusicDuck = mMusicDuck < targetDuck
                ? MathF.Min(targetDuck, mMusicDuck + MUSIC_DUCK_SPEED * deltaTime)
                : MathF.Max(targetDuck, mMusicDuck - MUSIC_DUCK_SPEED * deltaTime);
            UpdateBackgroundMusicVolume();

            if (!mIsMusicEnabled)
                return;

            if (mBackgroundMusic != null)
            {
                if (mBackgroundMusic.Status != SoundStatus.Stopped)
                    return;

                mBackgroundMusic.Dispose();
                mBackgroundMusic = null;
                mMusicGapRemaining = RollMusicGap();
                return;
            }

            mMusicGapRemaining -= deltaTime;
            if (mMusicGapRemaining <= 0f)
            {
                StartMusicTrack();
            }
        }

        private void StartMusicTrack()
        {
            try
            {
                var track = mMusic[Random.Shared.Next(mMusic.Count)];
                mBackgroundMusic = new Music(track.Path)
                {
                    IsLooping = false,
                    Volume = MusicVol * mMusicDuck,
                    Pitch = 1f
                };
                mBackgroundMusic.Play();
                MusicStarted?.Invoke(track);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error playing background music: {ex.Message}");
                mIsMusicEnabled = false;
            }
        }

        public void TickMenuMusic(bool onMenu, int volume)
        {
            if (mIsDisposed)
                return;

            if (!onMenu)
            {
                StopMenuMusic();
                return;
            }

            if (mMenuMusic == null && !mHasMenuMusicFailed)
            {
                try
                {
                    mMenuMusic = new Music(MENU_MUSIC) { IsLooping = true };
                    mMenuMusic.Play();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error playing menu music: {ex.Message}");
                    mMenuMusic = null;
                    mHasMenuMusicFailed = true;
                }
            }

            if (mMenuMusic != null)
                mMenuMusic.Volume = volume;
        }

        private void StopMenuMusic()
        {
            if (mMenuMusic == null)
                return;

            mMenuMusic.Stop();
            mMenuMusic.Dispose();
            mMenuMusic = null;
        }

        public void UpdateBackgroundMusicVolume()
        {
            if (mBackgroundMusic != null)
                mBackgroundMusic.Volume = MusicVol * mMusicDuck;
        }

        private float UpdateRecords()
        {
            float loudest = 0f;
            List<Vector3i>? finished = null;

            foreach (var (pos, sound) in mPlayingRecords)
            {
                if (sound.Status == SoundStatus.Stopped)
                {
                    (finished ??= new List<Vector3i>()).Add(pos);
                    continue;
                }

                float falloff = RecordFalloff(pos);
                sound.Volume = SfxVol * falloff;
                loudest = MathF.Max(loudest, falloff);
            }

            if (finished != null)
            {
                foreach (var pos in finished)
                {
                    StopRecord(pos);
                }
            }

            return loudest;
        }

        private float RecordFalloff(Vector3i pos)
        {
            var center = new Vector3(pos.X + 0.5f, pos.Y + 0.5f, pos.Z + 0.5f);
            return Math.Clamp(1f - Vector3.Distance(center, ListenerPosition) / RECORD_MAX_DISTANCE, 0f, 1f);
        }

        /// <summary>Plays a sound; one shot sounds get a random pitch of 0.9 to 1.1 so repeats vary, and positioned ones pan.</summary>
        public void PlayAudio(string filePath, int vol, bool loop = false, float forcePitch = -1f, Vector3? at = null)
        {
            if (mIsDisposed)
                return;

            try
            {
                CleanupFinishedSounds();

                if (!mSoundBuffers.ContainsKey(filePath))
                {
                    var buffer = new SoundBuffer(filePath);
                    mSoundBuffers[filePath] = buffer;
                }

                float pitch = forcePitch >= 0f
                    ? forcePitch
                    : (loop ? 1f : 0.9f + (float)mRandom.NextDouble() * 0.2f);
                var sound = new Sound(mSoundBuffers[filePath])
                {
                    IsLooping = loop,
                    Volume = vol,
                    Pitch = pitch
                };

                if ((at ?? SoundOrigin) is { } origin)
                {
                    sound.IsSpatializationEnabled = false;
                    sound.Pan = PanToward(origin);

                    // A world effect's volume was faded by its distance as it started, so the full volume is worked back from that
                    var positioned = new Positioned() { Origin = origin };
                    if (at == null && SoundOriginRange is { } range && range > 0f)
                    {
                        float fade = Fade(origin, range);
                        if (fade >= MIN_START_FADE)
                        {
                            positioned.FullVolume = vol / fade;
                            positioned.Range = range;
                        }
                    }

                    mPositioned[sound] = positioned;
                }

                mActiveSounds.Add(sound);
                sound.Play();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error playing audio {filePath}: {ex.Message}");
            }
        }

        public void UpdatePositionedSounds()
        {
            if (mIsDisposed)
                return;

            foreach (var (sound, p) in mPositioned)
            {
                try
                {
                    sound.Pan = PanToward(p.Origin);
                    if (p.FullVolume is { } full)
                        sound.Volume = full * Fade(p.Origin, p.Range);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error updating sound: {ex.Message}");
                }
            }
        }

        private float Fade(Vector3 origin, float range) =>
            Math.Clamp(1f - Vector3.Distance(origin, ListenerPosition) / range, 0f, 1f);

        private float PanToward(Vector3 origin)
        {
            var toSound = origin - ListenerPosition;
            toSound.Y = 0f;
            float distance = toSound.Length();
            if (distance < 0.01f)
                return 0f;

            float side = Math.Clamp(Vector3.Dot(toSound / distance, ListenerRight), -1f, 1f);
            return side * PAN_STRENGTH * MathF.Min(1f, distance / 2f);
        }

        public void PlayRecord(Vector3i pos, string filePath)
        {
            StopRecord(pos);

            if (mIsDisposed)
                return;

            try
            {
                CleanupFinishedSounds();

                if (!mSoundBuffers.ContainsKey(filePath))
                    mSoundBuffers[filePath] = new SoundBuffer(filePath);

                var sound = new Sound(mSoundBuffers[filePath])
                {
                    IsLooping = false,
                    Volume = SfxVol * RecordFalloff(pos),
                    Pitch = 1f
                };

                mPlayingRecords[pos] = sound;
                sound.Play();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error playing record {filePath}: {ex.Message}");
            }
        }

        public void StopRecord(Vector3i pos)
        {
            if (!mPlayingRecords.TryGetValue(pos, out var sound))
                return;

            try
            {
                sound.Stop();
                sound.Dispose();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error stopping record: {ex.Message}");
            }

            mPlayingRecords.Remove(pos);
        }

        public void PlayLandingSound(BlockBreakMaterial material)
        {
            if (mIsDisposed) 
                return;
            
            string? path = GetContactSoundPath(material);
            
            if (path != null)
            {
                PlayAudio(path, SfxVol / 2, false, 0.75f);
            }
        }

        public void Stop()
        {
            if (mIsDisposed)
                return;

            // Also clears the enabled flag, so TickMusic doesn't restart a track after Stop()
            mIsMusicEnabled = false;
            if (mBackgroundMusic != null)
            {
                mBackgroundMusic.Stop();
                mBackgroundMusic.Dispose();
                mBackgroundMusic = null;
            }

            foreach (var sound in mActiveSounds)
            {
                try
                {
                    sound.Stop();
                    sound.Dispose();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error stopping sound: {ex.Message}");
                }
            }

            mActiveSounds.Clear();
            mPositioned.Clear();

            foreach (var sound in mPlayingRecords.Values)
            {
                try
                {
                    sound.Stop();
                    sound.Dispose();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error stopping record: {ex.Message}");
                }
            }

            mPlayingRecords.Clear();
        }

        public void PlayBlockBreakSound(BlockBreakMaterial material, float volumeScale = 1f)
        {
            if (mIsDisposed) 
                return;

            string? path = GetBreakSoundPath(material);
            
            if (path != null)
            {
                PlayAudio(path, (int)(SfxVol * Math.Clamp(volumeScale, 0f, 1f)), false);
            }
        }

        public void PlayItemBreakSound(float volumeScale = 1f)
        {
            if (mIsDisposed)
                return;

            PlayAudio("Resources/Audio/Break.ogg", (int)(SfxVol * Math.Clamp(volumeScale, 0f, 1f)), false);
        }

        public void PlayBlockContactSound(BlockBreakMaterial material, int volume = -1)
        {
            if (mIsDisposed) 
                return;

            if (volume == -1)
                volume = SfxVol;

            string? path = GetContactSoundPath(material);
            
            if (path != null)
            {
                PlayAudio(path, volume, false);
            }
        }

        private string? GetBreakSoundPath(BlockBreakMaterial material)
        {
            return material switch
            {
                BlockBreakMaterial.Grass => "Resources/Audio/GrassBreak.ogg",
                BlockBreakMaterial.Dirt => "Resources/Audio/DirtBreak.ogg",
                BlockBreakMaterial.Stone => "Resources/Audio/StoneBreak.ogg",
                BlockBreakMaterial.Glass => "Resources/Audio/GlassBreak.ogg",
                BlockBreakMaterial.Wool => "Resources/Audio/WoolBreak.ogg",
                BlockBreakMaterial.Sand => "Resources/Audio/SandBreak.ogg",
                BlockBreakMaterial.Gravel => "Resources/Audio/GravelBreak.ogg",
                BlockBreakMaterial.Wooden => "Resources/Audio/WoodenBreak.ogg",
                BlockBreakMaterial.Fire => "Resources/Audio/SteamHiss.ogg",
                _ => null
            };
        }

        private string? GetContactSoundPath(BlockBreakMaterial material)
        {
            return material switch
            {
                BlockBreakMaterial.Dirt => RandomContactSound("Dirt", "DirtWalk", 3),
                BlockBreakMaterial.Grass => RandomContactSound("Grass", "GrassWalk", 3),
                BlockBreakMaterial.Stone => RandomContactSound("Stone", "StoneWalk", 3),
                BlockBreakMaterial.Glass => RandomContactSound("Stone", "StoneWalk", 3),
                BlockBreakMaterial.Wool => RandomContactSound("Wool", "WoolWalk", 2),
                BlockBreakMaterial.Sand => RandomContactSound("Sand", "SandWalk", 2),
                BlockBreakMaterial.Gravel => RandomContactSound("Gravel", "GravelWalk", 3),
                BlockBreakMaterial.Wooden => RandomContactSound("Wood", "WoodWalk", 3),
                BlockBreakMaterial.Water => RandomContactSound("Water", "Water", 3),
                _ => null
            };
        }

        private string RandomContactSound(string folder, string prefix, int count)
        {
            int index = mRandom.Next(1, count + 1);

            return $"Resources/Audio/Walking/{folder}/{prefix}{index}.ogg";
        }

        public void PlayPickupSound()
        {
            if (mIsDisposed)
                return;

            PlayAudio("Resources/Audio/ItemPop.ogg", SfxVol, false);
        }

        public void PlayMunchSound()
        {
            if (mIsDisposed)
                return;

            PlayAudio("Resources/Audio/Eat.ogg", SfxVol, false);
        }

        public void PlayPlayerHurtSound()
        {
            if (mIsDisposed)
                return;

            PlayAudio("Resources/Audio/PlayerHurt.ogg", SfxVol, false);
        }

        public void CleanupFinishedSounds()
        {
            if (mIsDisposed)
                return;

            for (int i = mActiveSounds.Count - 1; i >= 0; i--)
            {
                try
                {
                    if (mActiveSounds[i].Status == SoundStatus.Stopped)
                    {
                        mPositioned.Remove(mActiveSounds[i]);
                        mActiveSounds[i].Dispose();
                        mActiveSounds.RemoveAt(i);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error cleaning up sound: {ex.Message}");
                    mPositioned.Remove(mActiveSounds[i]);
                    mActiveSounds.RemoveAt(i);
                }
            }
        }

        public void Dispose()
        {
            if (mIsDisposed)
                return;

            Console.WriteLine("Disposing AudioManager...");

            try
            {
                StopMenuMusic();

                if (mBackgroundMusic != null)
                {
                    mBackgroundMusic.Stop();
                    mBackgroundMusic.Dispose();
                    mBackgroundMusic = null;
                }

                foreach (var sound in mActiveSounds)
                {
                    try
                    {
                        sound.Stop();
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error stopping sound during dispose: {ex.Message}");
                    }
                }

                foreach (var sound in mPlayingRecords.Values)
                {
                    try
                    {
                        sound.Stop();
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error stopping record during dispose: {ex.Message}");
                    }
                }

                // Give SFML's audio thread a moment to stop each sound before disposing, which can crash otherwise
                System.Threading.Thread.Sleep(50);

                foreach (var sound in mActiveSounds)
                {
                    try
                    {
                        sound.Dispose();
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error disposing sound: {ex.Message}");
                    }
                }

                mActiveSounds.Clear();
                mPositioned.Clear();

                foreach (var sound in mPlayingRecords.Values)
                {
                    try
                    {
                        sound.Dispose();
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error disposing record: {ex.Message}");
                    }
                }

                mPlayingRecords.Clear();

                foreach (var buffer in mSoundBuffers.Values)
                {
                    try
                    {
                        buffer.Dispose();
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error disposing sound buffer: {ex.Message}");
                    }
                }

                mSoundBuffers.Clear();

                Console.WriteLine("AudioManager disposed successfully");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error during AudioManager disposal: {ex.Message}");
            }
            finally
            {
                mIsDisposed = true;
                GC.SuppressFinalize(this);
            }
        }

        ~AudioManager()
        {
            if (!mIsDisposed)
            {
                Console.WriteLine("AudioManager finalizer called - dispose was not called properly!");
                Dispose();
            }
        }
    }
}