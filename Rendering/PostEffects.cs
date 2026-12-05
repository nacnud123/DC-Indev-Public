namespace DCI.Rendering;

public enum PostEffect
{
    None,
    Ascii,
    Crt,
    Psx,
    GameBoy,
    Vhs,
    Dither,
    Outline
}

public static class PostEffects
{
    public static readonly string[] Names =
    [
        "None", "ASCII", "CRT", "PSX", "Game Boy", "VHS", "1-bit Dither", "Toon Outline"
    ];
    
    public static string FileFor(PostEffect e) => e switch
    {
        PostEffect.Ascii => "ascii",
        PostEffect.Crt => "crt",
        PostEffect.Psx => "psx",
        PostEffect.GameBoy => "gameboy",
        PostEffect.Vhs => "vhs",
        PostEffect.Dither => "dither",
        PostEffect.Outline => "outline",
        _ => "",
    };

    public static int RenderScale(PostEffect e, int windowHeight) => e switch
    {
        PostEffect.Psx => Math.Max(1, windowHeight / 240),
        PostEffect.GameBoy => Math.Max(1, windowHeight / 144),
        PostEffect.Dither => Math.Max(1, windowHeight / 360),
        _ => 1
    };

    public static Vector2 SnapGrid;

    public static bool UseAffine;
}