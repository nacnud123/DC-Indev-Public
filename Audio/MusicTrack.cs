namespace DCI.Audio;

/// <summary>A background music file and who made it, for the now playing toast</summary>
public sealed record MusicTrack(string Path, string Title, string Artist);