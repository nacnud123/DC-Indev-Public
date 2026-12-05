using System.Runtime.InteropServices;

namespace DCI.Terrain;

[StructLayout(LayoutKind.Sequential, Pack = 1)] public struct ChunkVertex
{
    public float X, Y, Z;
    public ushort U, V;
    public sbyte NormalX, NormalY, NormalZ, NormalPad;
    public byte Sky, Shade, FluidAnim, LightPad;
    public byte LightR, LightG, LightB, BlockPad;
    public byte TintR, TintG, TintB, TintPad;

    public const int SIZE = 32;

    public const float UV_SCALE = 32768f;

    public static byte UNorm8(float v) => (byte)Math.Clamp((int)MathF.Round(v * 255f), 0, 255);
    public static sbyte SNorm8(float v) => (sbyte)Math.Clamp((int)MathF.Round(v * 127f), -127, 127);
    public static ushort Uv(float v) => (ushort)Math.Clamp((int)MathF.Round(v * UV_SCALE), 0, ushort.MaxValue);
}