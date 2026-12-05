using Silk.NET.OpenGL;

namespace DCI.Rendering;

/// <summary>The game's one OpenGL context, set once in Game.Load.</summary>
internal static class GlContext
{
    internal static GL Gl { get; set; } = null!;
}
