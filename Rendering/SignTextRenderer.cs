using Silk.NET.OpenGL;
using DCI.BlockEntities;
using DCI.GameEntity;
using DCI.Terrain;
using DCI.Terrain.Blocks.Interaction;

namespace DCI.Rendering;

/// <summary>Draws sign text as 3D quads on the board with an 8x8 bitmap font, so it turns and culls with the sign.</summary>
public class SignTextRenderer : IDisposable
{
    private const int STRIDE = 8;
    private const float MAX_DISTANCE = 24f;
    private const int CHAR_PX = 8;

    private const float CHAR_WORLD_SIZE = 0.85f / (15f * CHAR_PX);

    private const float HALF_T = 1f / 16f;
    private const float PY0 = 0.5f, PY1 = 0.9f;

    private const float WALL_THICK = 1f / 16f;
    private const float WALL_FACE_T = 0.5f - WALL_THICK;
    private const float WALL_Y0 = 0.3f, WALL_Y1 = 0.7f;

    private const float FACE_OFFSET = 1f / 16f / 8f;

    private uint mVao, mVbo;
    private uint mFontTexture;
    private bool mIsInitialized;
    private int mCharCount;
    private readonly Dictionary<char, int> mCharIndex = new();
    private readonly List<float> mScratch = new();

    public void Init()
    {
        BuildFontAtlas();

        var gl = GlContext.Gl;
        mVao = gl.GenVertexArray();
        mVbo = gl.GenBuffer();

        gl.BindVertexArray(mVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVbo);

        uint stride = STRIDE * sizeof(float);
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, stride, 0);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(1, 2, GLEnum.Float, false, stride, (nint)(3 * sizeof(float)));
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(2, 3, GLEnum.Float, false, stride, (nint)(5 * sizeof(float)));
        gl.EnableVertexAttribArray(2);

        gl.BindVertexArray(0);
        mIsInitialized = true;
    }

    /// <summary>Builds the 8x8 bitmap font: one bitmask per glyph, mapped from char to atlas column</summary>
    private void BuildFontAtlas()
    {
        var glyphs = new Dictionary<char, ulong>()
        {
            [' '] = 0x0000000000000000UL,
            ['.'] = 0x0000000000003018UL,
            ['\''] = 0x0808080000000000UL,
            ['`'] = 0x1008000000000000UL,
            ['^'] = 0x183C660000000000UL,
            ['"'] = 0x6666220000000000UL,
            [','] = 0x0000000000183018UL,
            [':'] = 0x0000001818000000UL,
            [';'] = 0x0000001818083000UL,
            ['i'] = 0x0018001818181800UL,
            ['l'] = 0x1818181818181800UL,
            ['!'] = 0x1818181818001800UL,
            ['+'] = 0x00183C3C18000000UL,
            ['_'] = 0x000000000000FF00UL,
            ['-'] = 0x000000FF00000000UL,
            ['?'] = 0x3C42020C08000800UL,
            ['|'] = 0x0808080808080800UL,
            ['/'] = 0x0204081020408000UL,
            ['\\'] = 0x4020100804020000UL,
            ['('] = 0x0C181818180C0000UL,
            [')'] = 0x300C0C0C0C300000UL,
            ['{'] = 0x0E181830181E0000UL,
            ['}'] = 0x700C0C060C700000UL,
            ['['] = 0x3C303030303C0000UL,
            [']'] = 0x3C0C0C0C0C3C0000UL,
            ['<'] = 0x0C183060180C0000UL,
            ['>'] = 0x306018060C300000UL,
            ['t'] = 0x08083E0808080600UL,
            ['f'] = 0x0E18187E18181800UL,
            ['j'] = 0x0606060606663C00UL,
            ['r'] = 0x0000366E66606000UL,
            ['x'] = 0x0000663C183C6600UL,
            ['n'] = 0x00006E7666666600UL,
            ['u'] = 0x0000666666663E00UL,
            ['v'] = 0x0000666666663C00UL,
            ['c'] = 0x00003C6660603C00UL,
            ['z'] = 0x00007E060C187E00UL,
            ['X'] = 0x6666663C3C666600UL,
            ['Y'] = 0x6666663C18181800UL,
            ['U'] = 0x6666666666663C00UL,
            ['J'] = 0x1E0C0C0C6C6C3800UL,
            ['C'] = 0x3C66606060663C00UL,
            ['L'] = 0x60606060607E0000UL,
            ['Q'] = 0x3C66666676663C06UL,
            ['0'] = 0x3C66666E76663C00UL,
            ['O'] = 0x3C66666666663C00UL,
            ['Z'] = 0x7E060C1830607E00UL,
            ['m'] = 0x0000ECFED6D6C600UL,
            ['w'] = 0x0000C6C6D6FE6C00UL,
            ['q'] = 0x00003E66663E063EUL,
            ['p'] = 0x00006E76666E6060UL,
            ['d'] = 0x06063E6666663E00UL,
            ['b'] = 0x60606E7666667E00UL,
            ['k'] = 0x006066787866E600UL,
            ['h'] = 0x60606E7666666600UL,
            ['a'] = 0x00003C063E663E00UL,
            ['o'] = 0x00003C6666663C00UL,
            ['e'] = 0x00003C667E603C00UL,
            ['g'] = 0x00003E66663E063CUL,
            ['s'] = 0x00003C603C063C00UL,
            ['y'] = 0x00006666663E063CUL,
            ['I'] = 0x003C181818181818UL,
            ['S'] = 0x3C66603C06663C00UL,
            ['T'] = 0x007E181818181818UL,
            ['A'] = 0x183C667E66666600UL,
            ['D'] = 0x7C66666666667C00UL,
            ['E'] = 0x7E60607C60607E00UL,
            ['F'] = 0x7E60607C60606000UL,
            ['G'] = 0x3C66606E66663C00UL,
            ['H'] = 0x6666667E66666600UL,
            ['K'] = 0x666C7870786C6600UL,
            ['N'] = 0x66767E6E66666600UL,
            ['P'] = 0x7C66667C60606000UL,
            ['R'] = 0x7C66667C6C666600UL,
            ['V'] = 0x6666666666663C00UL,
            ['*'] = 0x0066663CFF3C6600UL,
            ['#'] = 0x367F36367F360000UL,
            ['M'] = 0xC6EEFED6C6C6C600UL,
            ['W'] = 0xC6C6C6D6FEEEC600UL,
            ['&'] = 0x386C6C3876DCCE76UL,
            ['8'] = 0x3C66663C66663C00UL,
            ['%'] = 0x6066060C18306600UL,
            ['B'] = 0x7C66667C66667C00UL,
            ['@'] = 0x3C66736B6B3E0000UL,
            ['$'] = 0x187E603C067E1800UL,
            ['2'] = 0x3C66060C18307E00UL,
            ['3'] = 0x3C66061C06663C00UL,
            ['4'] = 0x060E1E667F060600UL,
            ['5'] = 0x7E607C0606663C00UL,
            ['6'] = 0x1C30607C66663C00UL,
            ['7'] = 0x7E060C1830303000UL,
            ['9'] = 0x3C66663E06663C00UL,
            ['1'] = 0x0C1C0C0C0C0C3C00UL,
            ['='] = 0x0000FF0000FF0000UL,
            ['~'] = 0x0000000072CC0000UL,
        };

        var chars = new List<char>(glyphs.Keys);
        mCharCount = chars.Count;
        for (int i = 0; i < chars.Count; i++)
        {
            mCharIndex[chars[i]] = i;
        }

        int width = mCharCount * CHAR_PX;
        byte[] pixels = new byte[width * CHAR_PX * 4];

        for (int ci = 0; ci < chars.Count; ci++)
        {
            ulong glyph = glyphs[chars[ci]];
            for (int row = 0; row < CHAR_PX; row++)
            {
                byte rowBits = (byte)((glyph >> (56 - row * 8)) & 0xFF);
                for (int col = 0; col < CHAR_PX; col++)
                {
                    bool lit = (rowBits & (0x80 >> col)) != 0;
                    int idx = ((row * width) + (ci * CHAR_PX + col)) * 4;
                    byte val = lit ? (byte)255 : (byte)0;
                    pixels[idx + 0] = val;
                    pixels[idx + 1] = val;
                    pixels[idx + 2] = val;
                    pixels[idx + 3] = val;
                }
            }
        }

        var gl = GlContext.Gl;
        mFontTexture = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, mFontTexture);

        unsafe
        {
            gl.TexImage2D<byte>(TextureTarget.Texture2D, 0, InternalFormat.Rgba,
                (uint)width, (uint)CHAR_PX, 0, PixelFormat.Rgba, PixelType.UnsignedByte, pixels);
        }

        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.Nearest);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Nearest);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.ClampToEdge);
    }

    public void Render(World world, IEnumerable<SignData> signs, Camera camera, Matrix4x4 viewProj)
    {
        if (!mIsInitialized)
            return;

        var gl = GlContext.Gl;
        bool boundOnce = false;

        foreach (var sign in signs)
        {
            bool anyLine = false;
            foreach (var line in sign.Lines)
            {
                if (!string.IsNullOrEmpty(line))
                {
                    anyLine = true;
                    break;
                }
            }
            if (!anyLine)
                continue;

            var pos = sign.Position;
            var center = new Vector3(pos.X + .5f, pos.Y + .5f, pos.Z + .5f);
            if (Vector3.Distance(camera.Position, center) > MAX_DISTANCE)
                continue;

            mScratch.Clear();
            int meta = world.GetMetadata(pos.X, pos.Y, pos.Z);
            var blockType = world.GetBlock(pos.X, pos.Y, pos.Z);
            if (blockType != BlockType.Sign && blockType != BlockType.WallSign)
                continue; // block entity outlived its block (broken by someone else, chunk swapped out)

            float angle, faceT, yLo, yHi;
            if (blockType == BlockType.WallSign)
            {
                int facing = BlockWallSign.Facing(meta);
                angle = facing switch { 1 => MathF.PI, 3 => -MathF.PI / 2f, 4 => MathF.PI / 2f, _ => 0f };
                faceT = WALL_FACE_T;
                yLo = WALL_Y0;
                yHi = WALL_Y1;
            }
            else
            {
                angle = BlockSign.RotationRadians(meta);
                faceT = -HALF_T;
                yLo = PY0;
                yHi = PY1;
            }

            BuildSignText(sign.Lines, pos.X + .5f, pos.Y, pos.Z + .5f, angle, faceT, yLo, yHi);

            if (mScratch.Count == 0)
                continue;

            int sky = world.GetSkyLight(pos.X, pos.Y, pos.Z);
            int block = world.GetBlockLight(pos.X, pos.Y, pos.Z);

            gl.BindVertexArray(mVao);
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVbo);
            gl.BufferData<float>(BufferTargetARB.ArrayBuffer, mScratch.ToArray(), BufferUsageARB.DynamicDraw);

            GlRenderBackend.Active.BeginEntity(0f, sky / (float)Chunk.MAX_LIGHT, block / (float)Chunk.MAX_LIGHT);
            GlRenderBackend.Active.SetFloat("ambientStrength", 1f);
            GlRenderBackend.Active.SetVector3("lightDir", Vector3.Zero);
            GlRenderBackend.Active.SetMatrix4("mvp", viewProj);

            if (!boundOnce)
            {
                gl.ActiveTexture(TextureUnit.Texture0);
                gl.BindTexture(TextureTarget.Texture2D, mFontTexture);
                boundOnce = true;
            }

            gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)(mScratch.Count / STRIDE));
        }

        if (boundOnce)
        {
            gl.BindVertexArray(0);
        }
    }

    /// <summary>Lays out up to 4 centred lines, one quad per glyph, using AddSign's rotation and winding so text turns and culls with the board</summary>
    private void BuildSignText(string[] lines, float pivotX, float y, float pivotZ, float angle,
        float faceT, float yLo, float yHi)
    {
        float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
        Vector3 Pt(float lx, float lz, float ly) => new(pivotX + lx * cos - lz * sin, ly, pivotZ + lx * sin + lz * cos);
        Vector3 RotN(float nx, float nz) => new(nx * cos - nz * sin, 0, nx * sin + nz * cos);

        var normal = RotN(0, -1);
        float t = faceT - FACE_OFFSET;
        float slotHeight = (yHi - yLo) / lines.Length;
        float charAdvance = CHAR_PX * CHAR_WORLD_SIZE;
        int spaceIndex = mCharIndex.GetValueOrDefault(' ', 0);

        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (string.IsNullOrEmpty(line))
                continue;

            float centerY = y + yHi - (i + 0.5f) * slotHeight;
            float topH = centerY + charAdvance / 2f;
            float bottomH = centerY - charAdvance / 2f;
            // Local w runs toward the viewer's left on this face, so the cursor counts down to keep text left to right
            float cursor = (line.Length * charAdvance) / 2f;

            foreach (char c in line)
            {
                int idx = mCharIndex.TryGetValue(c, out var found) ? found : spaceIndex;
                if (idx != spaceIndex)
                {
                    float u0 = idx / (float)mCharCount;
                    float u1 = (idx + 1) / (float)mCharCount;
                    float rightW = cursor;
                    float leftW = cursor - charAdvance;

                    var pBL = Pt(leftW, t, bottomH);
                    var pTR = Pt(rightW, t, topH);
                    var pBR = Pt(rightW, t, bottomH);
                    var pTL = Pt(leftW, t, topH);

                    // Smaller w is the viewer's right, so u0 goes on rightW to keep letters unmirrored
                    AddV(pBL, u1, 1f, normal);
                    AddV(pTR, u0, 0f, normal);
                    AddV(pBR, u0, 1f, normal);
                    AddV(pBL, u1, 1f, normal);
                    AddV(pTL, u1, 0f, normal);
                    AddV(pTR, u0, 0f, normal);
                }

                cursor -= charAdvance;
            }
        }
    }

    private void AddV(Vector3 p, float u, float v, Vector3 n)
    {
        mScratch.Add(p.X); mScratch.Add(p.Y); mScratch.Add(p.Z);
        mScratch.Add(u); mScratch.Add(v);
        mScratch.Add(n.X); mScratch.Add(n.Y); mScratch.Add(n.Z);
    }

    public void Dispose()
    {
        if (!mIsInitialized)
            return;

        var gl = GlContext.Gl;
        gl.DeleteVertexArray(mVao);
        gl.DeleteBuffer(mVbo);
        gl.DeleteTexture(mFontTexture);
        mIsInitialized = false;
    }
}
