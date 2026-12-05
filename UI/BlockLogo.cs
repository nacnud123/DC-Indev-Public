using System.Numerics;
using ImGuiNET;
using Silk.NET.OpenGL;
using DCI.Rendering;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using Shader = DCI.Rendering.Shader;

namespace DCI.UI;

/// <summary>Builds a 3D logo out of stone cubes from a pixel font and renders it into a texture for the title screen</summary>
public sealed class BlockLogo : IDisposable
{
    private static readonly string[] LINES = ["DUNCAN", "CRAFT", "INDEV"];
    private const int GLYPH_ROWS = 5, LETTER_GAP = 1, LINE_GAP = 2;
    private const float DROP_HEIGHT = 12f, DROP_SECONDS = 0.6f, STAGGER_SECONDS = 0.012f;
    private const int TARGET_W = 1536, TARGET_H = 768;
    private const int FLOATS_PER_VERTEX = 6;

    public const float ASPECT = TARGET_W / (float)TARGET_H;

    private static readonly Dictionary<char, string[]> FONT = new()
    {
        ['A'] = [
            " ## ", 
            "#  #", 
            "####", 
            "#  #", 
            "#  #"],
        ['C'] = [
            " ###", 
            "#   ", 
            "#   ", 
            "#   ", 
            " ###"],
        ['D'] = [
            "### ", 
            "#  #", 
            "#  #", 
            "#  #", 
            "### "],
        ['E'] = [
            "####", 
            "#   ", 
            "### ", 
            "#   ", 
            "####"],
        ['H'] = [
            "#  #", 
            "#  #", 
            "####", 
            "#  #", 
            "#  #"],
        ['N'] = [
            "#   #", 
            "##  #", 
            "# # #", 
            "#  ##", 
            "#   #"],
        ['O'] = [
            " ## ", 
            "#  #", 
            "#  #", 
            "#  #", 
            " ## "],
        ['R'] = [
            "### ", 
            "#  #", 
            "### ", 
            "# # ", 
            "#  #"],
        ['S'] = [
            " ###", 
            "#   ", 
            " ## ", 
            "   #", 
            "### "],
        ['T'] = [
            "###", 
            " # ", 
            " # ", 
            " # ", 
            " # "],
        ['W'] = [
            "#   #", 
            "#   #", 
            "# # #", 
            "## ##", 
            "#   #"],
        ['U'] = [
            "#  #", 
            "#  #", 
            "#  #", 
            "#  #", 
            "####"],
        ['F'] = [
            "####", 
            "#   ", 
            "### ", 
            "#   ", 
            "#   "],
        ['I'] = [
            "###", 
            " # ", 
            " # ", 
            " # ", 
            "###"],
        ['V'] = [
            "# #", 
            "# #", 
            "# #", 
            "# #", 
            " # "],
        [' '] = ["  ", "  ", "  ", "  ", "  "],
    };

    private readonly IRenderHandle mTarget = RenderBackend.Current.CreateRenderTarget(TARGET_W, TARGET_H);

    private readonly Shader mShader = new(File.ReadAllText("Shaders/BlockIconVert.glsl"),
        File.ReadAllText("Shaders/BlockIconFrag.glsl"));

    private readonly Texture mWorldTexture;
    private readonly uint mVao, mVbo;

    private readonly List<(int X, int Y)> mCells = [];
    private readonly HashSet<(int, int)> mFilled = [];
    private float mWidth, mHeight;

    private float mTime;
    private int mVertexCount;
    private bool mIsSettled;

    public BlockLogo(Texture worldTexture)
    {
        mWorldTexture = worldTexture;
        Layout();

        var gl = GlContext.Gl;
        mVao = gl.GenVertexArray();
        mVbo = gl.GenBuffer();
        gl.BindVertexArray(mVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVbo);
        const uint stride = FLOATS_PER_VERTEX * sizeof(float);
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, stride, 0);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(1, 2, GLEnum.Float, false, stride, (nint)(3 * sizeof(float)));
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(2, 1, GLEnum.Float, false, stride, (nint)(5 * sizeof(float)));
        gl.EnableVertexAttribArray(2);
        gl.BindVertexArray(0);
    }

    public void Replay()
    {
        mTime = 0f;
        mIsSettled = false;
    }

    private void Layout()
    {
        int lineCount = LINES.Length;
        mHeight = lineCount * GLYPH_ROWS + (lineCount - 1) * LINE_GAP;

        for (int line = 0; line < lineCount; line++)
        {
            var glyphs = LINES[line].Select(c => FONT[c]).ToList();
            int lineWidth = glyphs.Sum(g => g[0].Length) + (glyphs.Count - 1) * LETTER_GAP;
            mWidth = MathF.Max(mWidth, lineWidth);

            int x = -lineWidth / 2;
            int top = (int)(mHeight / 2) - line * (GLYPH_ROWS + LINE_GAP);
            foreach (var glyph in glyphs)
            {
                for (int row = 0; row < GLYPH_ROWS; row++)
                {
                    for (int col = 0; col < glyph[row].Length; col++)
                    {
                        if (glyph[row][col] != ' ')
                        {
                            mCells.Add((x + col, top - row));
                        }
                    }
                }

                x += glyph[0].Length + LETTER_GAP;
            }
        }

        foreach (var c in mCells)
        {
            mFilled.Add(c);
        }

        // Bottom row first, left to right: a block only ever falls through cells above its own, which land after it,
        // so nothing passes through a block that has already landed
        mCells.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
    }

    private float[] BuildMesh(float time)
    {
        var verts = new List<float>(mCells.Count * FLOATS_PER_VERTEX * 36);
        var stone = BlockRegistry.GetSideTexture(BlockType.Stone);

        for (int i = 0; i < mCells.Count; i++)
        {
            var (x, y) = mCells[i];
            int faces = HeldBlockShape.FRONT;
            if (!mFilled.Contains((x, y + 1))) faces |= HeldBlockShape.TOP;
            if (!mFilled.Contains((x, y - 1))) faces |= HeldBlockShape.BOTTOM;
            if (!mFilled.Contains((x + 1, y))) faces |= HeldBlockShape.RIGHT;
            if (!mFilled.Contains((x - 1, y))) faces |= HeldBlockShape.LEFT;

            var min = new Vector3(x, y + DropOffset(i, time), 0f);
            BlockIconRenderer.AddBox(verts, min, min + Vector3.One, stone, stone, stone, stone, stone, stone, faces);
        }

        return verts.ToArray();
    }

    private static float DropOffset(int index, float time)
    {
        float t = Math.Clamp((time - index * STAGGER_SECONDS) / DROP_SECONDS, 0f, 1f);
        return DROP_HEIGHT * (1f - t) * (1f - t) * (1f - t);
    }

    /// <summary>Renders this frame's logo and draws it at window local centerX, top, width wide</summary>
    public void Draw(float dt, float centerX, float top, float width)
    {
        var gl = GlContext.Gl;
        mTime += dt;

        if (!mIsSettled)
        {
            var verts = BuildMesh(mTime);
            mVertexCount = verts.Length / FLOATS_PER_VERTEX;
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVbo);
            gl.BufferData<float>(BufferTargetARB.ArrayBuffer, verts, BufferUsageARB.DynamicDraw);
            mIsSettled = mTime >= (mCells.Count - 1) * STAGGER_SECONDS + DROP_SECONDS;
        }

        RenderBackend.Current.BeginRenderTarget(mTarget);
        bool culling = gl.IsEnabled(EnableCap.CullFace);
        gl.GetInteger(GetPName.FrontFace, out int frontFace);
        gl.Enable(EnableCap.CullFace);
        // AddBox winds its faces clockwise (the icon bake draws with culling off)
        gl.FrontFace(FrontFaceDirection.CW);

        // Far enough that the logo fits both across and up, with a tenth spare on each side
        float fov = float.DegreesToRadians(30f), tanHalf = MathF.Tan(fov / 2f);
        float distance = MathF.Max(mWidth * 0.55f / (tanHalf * ASPECT), mHeight * 0.55f / tanHalf);
        var eye = new Vector3(0f, -mHeight * 0.6f, distance);
        var view = Matrix4x4.CreateLookAt(eye, new Vector3(0f, 0.5f, 0.5f), Vector3.UnitY);
        var proj = Matrix4x4.CreatePerspectiveFieldOfView(fov, ASPECT, 1f, distance * 3f);

        mShader.Use();
        mShader.SetMatrix4("mvp", view * proj);
        mShader.SetVector3("tint", Vector3.One);
        mShader.SetInt("tex", 0);
        mWorldTexture.Use(TextureUnit.Texture0);
        gl.BindVertexArray(mVao);
        gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)mVertexCount);
        gl.BindVertexArray(0);

        gl.FrontFace((FrontFaceDirection)frontFace);
        if (!culling)
        {
            gl.Disable(EnableCap.CullFace);
        }

        RenderBackend.Current.EndRenderTarget();

        if (mTarget is not RenderTargetHandle rt)
            return;

        float height = width / ASPECT;
        var min = ImGui.GetWindowPos() + new Vector2(centerX - width / 2f, top);
        // Render targets are bottom row first, so v is flipped like the inventory doll
        ImGui.GetWindowDrawList().AddImage(new IntPtr(rt.ColorTexture.Handle), min, min + new Vector2(width, height),
            new Vector2(0f, 1f), new Vector2(1f, 0f));
    }

    public void Dispose()
    {
        var gl = GlContext.Gl;
        gl.DeleteVertexArray(mVao);
        gl.DeleteBuffer(mVbo);
        mShader.Dispose();
        mTarget.Dispose();
    }
}