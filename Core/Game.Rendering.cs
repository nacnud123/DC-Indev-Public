using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using Silk.NET.Input;
using DCI.Audio;
using DCI.BlockEntities;
using DCI.GameEntity;
using DCI.Particles;
using DCI.Rendering;
using DCI.Saving;
using DCI.Terrain;
using DCI.Terrain.Infinite;
using DCI.Items;
using DCI.Net;
using ImGuiNET;
using DCI.UI;
using DCI.Utils;
using System.Linq;
using SilkKey = Silk.NET.Input.Key;
using SilkMouseButton = Silk.NET.Input.MouseButton;
using Shader = DCI.Rendering.Shader;
namespace DCI.Core;

public partial class Game
{
    #region Render

    private void OnRenderFrame(double deltaTime)
    {
        try
        {
            RenderFrameInner(deltaTime);
        }
        catch (Exception e)
        {
            ShowError(e);
        }
    }

    /// <summary>Draws the world (optionally through the ASCII pass) and then the UI; the world is skipped on the error screen</summary>
    private void RenderFrameInner(double deltaTime)
    {
        var gl = GlContext.Gl;

        if (mWorld != null && mPlayer != null && CurrentState != GameState.Error)
        {
            UpdateTitle(deltaTime);

            mPostTime = (mPostTime + (float)deltaTime) % 3600f;

            int scale = PostEffects.RenderScale(Effect, mWindow.Size.Y);
            int sceneW = Math.Max(1, mWindow.Size.X / scale);
            int sceneH = Math.Max(1, mWindow.Size.Y / scale);

            PostEffects.SnapGrid = Effect == PostEffect.Psx ? new Vector2(sceneW, sceneH) * .5f : Vector2.Zero;
            PostEffects.UseAffine = Effect == PostEffect.Psx;

            if (Effect != PostEffect.None)
            {
                EnsurePostFbo(sceneW, sceneH);
                
                gl.BindFramebuffer(FramebufferTarget.Framebuffer, mAsciiFbo.Fbo);
                gl.Viewport(0, 0, (uint)sceneW, (uint)sceneH);
                gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
                using (AllocProbe.Measure("renderFrame"))
                {
                    mRenderer.RenderFrame((float)deltaTime, mTimeOfDay, mWorldGenSettings);
                }

                gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
                gl.Viewport(0, 0, (uint)mWindow.Size.X, (uint)mWindow.Size.Y);
                gl.Clear(ClearBufferMask.ColorBufferBit);
                gl.Disable(EnableCap.DepthTest);
                DrawPostEffect(sceneW, sceneH);
                gl.Enable(EnableCap.DepthTest);
            }
            else
            {
                gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
                gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
                using (AllocProbe.Measure("renderFrame"))
                {
                    mRenderer.RenderFrame((float)deltaTime, mTimeOfDay, mWorldGenSettings);
                }
            }

            PostEffects.SnapGrid = Vector2.Zero;
            PostEffects.UseAffine = false;
        }
        else
        {
            gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        }

        using (RenderDiag.Time("imgui"))
        {
            mImGuiController?.Render();
        }

        if (mIsScreenshotRequested)
        {
            mIsScreenshotRequested = false;
            SaveCameraScreenshot();
        }

        RenderDiag.EndFrame(deltaTime, DiagExtra);
    }

    private void SaveCameraScreenshot()
    {
        var size = mWindow.FramebufferSize;
        string path = Screenshots.NextPath("screenshot");
        GlContext.Gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        Screenshots.SaveAsync(Screenshots.ReadFramebuffer(size.X, size.Y), path);
        ShowTransient($"Saved screenshot as {Path.GetFileName(path)}", 3f);
    }

    private string DiagExtra()
    {
        if (mWorld == null || mPlayer == null) return "no world";
        int loaded = 0, meshed = 0;
        foreach (var c in mWorld.LoadedChunks)
        {
            loaded++;
        }
        var s = new System.Text.StringBuilder();
        s.Append($"chunks loaded {loaded}, renderDist {mPlayer.Camera.RenderDistance:F0}, entities {mWorld.Entities.Count}");
        s.Append($", skyLightPending {mWorld.PendingSkyLightNodes}");
        s.Append($" | fancy {GameSettings.UseFancyGraphics}, fx {Effect}, ui {GameSettings.UiScale}, win {mWindow.Size.X}x{mWindow.Size.Y}, state {CurrentState}");
        return s.ToString();
    }

    private void RenderDebugOverlayIfEnabled()
    {
        if (!mShowDebugOverlay)
            return;

        mDebugScreen.Render(mWorld, mPlayer, mWorldSeed, mLastFps, mLastTps, mRenderer.GetWeatherDebugInfo(),
            showWeatherButtons: mNetwork == null);

        if (mWorld != null && mPlayer != null)
        {
            NameTagRenderer.RenderEntityIds(mWorld.Entities, mPlayer.Camera, new Vector2(mWindow.Size.X, mWindow.Size.Y));
        }
    }

    private void UpdateTitle(double deltaTime)
    {
        mFrameCount++;
        mFpsTimer += deltaTime;

        if (mFpsTimer >= 1.0)
        {
            mLastFps = mFrameCount;
            mLastTps = mTickCount;

            string mode = mPlayer.IsFlying ? "FLY" : mPlayer.IsOnGround ? "WALK" : "AIR";
            if (mPlayer.IsSprinting)
                mode += "+SPRINT";

            var pos = mPlayer.Position;
            int chunkX = (int)(pos.X / Chunk.WIDTH);
            int chunkZ = (int)(pos.Z / Chunk.DEPTH);
            int renderDist = (int)mPlayer.Camera.RenderDistance;

            float hours24 = (mTimeOfDay * 24f + 6f) % 24f;
            int h = (int)hours24;
            int m = (int)((hours24 - h) * 60);
            string timeStr = $"{h:D2}:{m:D2}";

            mWindow.Title =
                $"DuncanCraft Indev | FPS:{mFrameCount} TPS:{mTickCount} | {mPlayer.SelectedBlock} | {pos.X:F1},{pos.Y:F1},{pos.Z:F1} Chunk:{chunkX},{chunkZ} [{mode}] Render:{renderDist} Time:{timeStr} Yaw:{mPlayer.Camera.Yaw:F0} Pitch:{mPlayer.Camera.Pitch:F0} Grab:{mIsCursorGrabbed} Mouse:{mMousePosition.X:F0},{mMousePosition.Y:F0} State:{CurrentState}{(mPlayer.Camera.IsThirdPerson ? $" F5-dist:{mPlayer.Camera.ThirdPersonDistance:F1}" : "")}";

            mFrameCount = 0;
            mTickCount = 0;
            mFpsTimer = 0;
        }
    }

    /// <summary>Builds the ASCII glyph atlas: each 8x8 glyph in its own column, sparse to dense, so the shader can pick by brightness</summary>
    private (uint texId, int charCount) LoadAsciiAtlas()
    {
        string chars =
            " .'`^\",:;il!i+_-?|/\\(){}[]<>tfjrxnuvczXYUJCLQ0OZmwqpdbkhaoegsyISTADEFGHKNPRVegsyIo*#MW&8%B@$23456791█";
        int charW = 8, charH = 8;

        // 64 bit mask per glyph; bit i is pixel (i%8, i/8)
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
            ['I'] = 0x3C181818181818UL,
            ['S'] = 0x3C66603C06663C00UL,
            ['T'] = 0x7E181818181818UL,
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
            ['█'] = 0xFFFFFFFFFFFFFFFFUL,
        };

        int width = chars.Length * charW;
        byte[] pixels = new byte[width * charH * 4];

        for (int ci = 0; ci < chars.Length; ci++)
        {
            ulong glyph = glyphs.TryGetValue(chars[ci], out var g) ? g : 0UL;
            for (int row = 0; row < charH; row++)
            {
                // Row 0 is the most significant byte, so shift by (56 minus row*8) to bring each row into the low byte
                byte rowBits = (byte)((glyph >> (56 - row * 8)) & 0xFF);
                for (int col = 0; col < charW; col++)
                {
                    bool lit = (rowBits & (0x80 >> col)) != 0;
                    int idx = ((row * width) + (ci * charW + col)) * 4;
                    byte val = lit ? (byte)255 : (byte)0;
                    pixels[idx + 0] = val;
                    pixels[idx + 1] = val;
                    pixels[idx + 2] = val;
                    pixels[idx + 3] = val;
                }
            }
        }

        var gl = GlContext.Gl;
        uint texId = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, texId);

        gl.TexImage2D<byte>(TextureTarget.Texture2D, 0, InternalFormat.Rgba,
            (uint)width, (uint)charH, 0, PixelFormat.Rgba, PixelType.UnsignedByte, pixels);

        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.Nearest);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Nearest);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.ClampToEdge);

        return (texId, chars.Length);
    }

    #endregion

    #region Cursor

    private void SetCursorGrabbed(bool grabbed)
    {
        mIsCursorGrabbed = grabbed;
        if (mMouse != null)
            mMouse.Cursor.CursorMode = grabbed ? CursorMode.Disabled : CursorMode.Normal;
        if (grabbed)
            mIsFirstMouse = true;
    }

    #endregion

    #region Helpers

    private void EnsurePostFbo(int width, int height)
    {
        if(mAsciiFbo != null && mAsciiFbo.Width == width && mAsciiFbo.Height == height)
            return;
        mAsciiFbo?.Dispose();
        mAsciiFbo = new AsciiFramebuffer(width, height);
    }
    
    private void DrawPostEffect(int sceneW, int sceneH)
    {
        var gl = GlContext.Gl;
        var shader = mPostShaders[Effect];
        shader.Use();

        shader.SetVector2("uScreenSize", new Vector2(mWindow.Size.X, mWindow.Size.Y));
        shader.SetVector2("uSceneSize", new Vector2(sceneW, sceneH));
        shader.SetFloat("uTime", mPostTime);

        gl.ActiveTexture(TextureUnit.Texture0);
        gl.BindTexture(TextureTarget.Texture2D, mAsciiFbo.ColorTexture);
        shader.SetInt("uScene", 0);

        shader.SetVector2("uCharSize", new Vector2(8, 8));
        shader.SetInt("uCharCount", mAsciiCharCount);
        gl.ActiveTexture(TextureUnit.Texture1);
        gl.BindTexture(TextureTarget.Texture2D, mAsciiAtlas);
        shader.SetInt("uAsciiAtlas", 1);

        gl.ActiveTexture(TextureUnit.Texture2);
        gl.BindTexture(TextureTarget.Texture2D, mAsciiFbo.DepthTexture);
        shader.SetInt("uDepth", 2);
        shader.SetFloat("uNear", mPlayer!.Camera.NearPlane);
        shader.SetFloat("uFar", mPlayer.Camera.FarPlane);

        gl.ActiveTexture(TextureUnit.Texture0);
        mFsQuad.Draw();
    }

    #endregion
}
