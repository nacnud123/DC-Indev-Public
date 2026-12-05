using DCI.Core;
using DCI.Terrain;

namespace DCI.Audio;

/// <summary>Sound effects the world/entity/block code triggers.</summary>
public interface IAudioManager
{
    int SfxVol { get; set; }
    int MusicVol { get; set; }

    void PlayAudio(string filePath, int vol, bool loop = false, float forcePitch = -1f, Vector3? at = null);
    void PlayLandingSound(BlockBreakMaterial material);
    void PlayBlockBreakSound(BlockBreakMaterial material, float volumeScale = 1f);
    void PlayBlockContactSound(BlockBreakMaterial material, int volume = -1);
    void PlayPickupSound();
    void PlayMunchSound();
    void PlayPlayerHurtSound();
}

/// <summary>Silent implementation for headless hosts (dedicated server).</summary>
public sealed class NullAudioManager : IAudioManager
{
    public int SfxVol { get; set; }
    public int MusicVol { get; set; }

    public void PlayAudio(string filePath, int vol, bool loop = false, float forcePitch = -1f, Vector3? at = null) { }
    public void PlayLandingSound(BlockBreakMaterial material) { }
    public void PlayBlockBreakSound(BlockBreakMaterial material, float volumeScale = 1f) { }
    public void PlayBlockContactSound(BlockBreakMaterial material, int volume = -1) { }
    public void PlayPickupSound() { }
    public void PlayMunchSound() { }
    public void PlayPlayerHurtSound() { }
}
