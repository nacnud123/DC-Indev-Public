using System.Runtime.InteropServices;
using Silk.NET.OpenGL;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using DCI.Terrain;

namespace DCI.Rendering;

public partial class GameRenderer
{
    private const int MAP_TILE = 1024;
    private const int MAP_MAX_SIDE = 8192;

    private static readonly float MapPixelsPerUnit = 32f / MathF.Sqrt(2f);

    private const float MAP_TIME_OF_DAY = 0.25f;

    /// <summary>F7: every loaded chunk from a fixed 2:1 dimetric camera, rendered in tiles and saved as one PNG</summary>
    public void CaptureIsometricMap(string path, WorldGenSettings settings, int windowWidth, int windowHeight)
    {
        if (mWorld == null)
            return;

        int minX = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxZ = int.MinValue;
        foreach (var chunk in mWorld.LoadedChunks)
        {
            chunk.RebuildMeshIfDirty();
            minX = Math.Min(minX, chunk.ChunkX * Chunk.WIDTH);
            minZ = Math.Min(minZ, chunk.ChunkZ * Chunk.DEPTH);
            maxX = Math.Max(maxX, (chunk.ChunkX + 1) * Chunk.WIDTH);
            maxZ = Math.Max(maxZ, (chunk.ChunkZ + 1) * Chunk.DEPTH);
        }

        if (minX > maxX)
            return;

        // Looking down 30 degrees from the +X +Z side gives the 2:1 diamonds of pixel art isometric maps
        var boxMin = new Vector3(minX, 0, minZ);
        var boxMax = new Vector3(maxX, Chunk.HEIGHT, maxZ);
        var center = (boxMin + boxMax) * 0.5f;
        float radius = (boxMax - boxMin).Length() * 0.5f;
        var toEye = new Vector3(MathF.Cos(MathF.PI / 6f) / MathF.Sqrt(2f), 0.5f, MathF.Cos(MathF.PI / 6f) / MathF.Sqrt(2f));
        float eyeDistance = radius + 10f;
        var view = Matrix4x4.CreateLookAt(center + toEye * eyeDistance, center, Vector3.UnitY);

        float left = float.MaxValue, right = float.MinValue, bottom = float.MaxValue, top = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? boxMin.X : boxMax.X, (i & 2) == 0 ? boxMin.Y : boxMax.Y, (i & 4) == 0 ? boxMin.Z : boxMax.Z);
            var v = Vector3.Transform(corner, view);
            left = MathF.Min(left, v.X);
            right = MathF.Max(right, v.X);
            bottom = MathF.Min(bottom, v.Y);
            top = MathF.Max(top, v.Y);
        }

        float ppu = MathF.Min(MapPixelsPerUnit, MathF.Min(MAP_MAX_SIDE / (right - left), MAP_MAX_SIDE / (top - bottom)));
        int width = (int)MathF.Ceiling((right - left) * ppu);
        int height = (int)MathF.Ceiling((top - bottom) * ppu);
        float tileUnits = MAP_TILE / ppu;

        var image = new Image<Rgb24>(width, height);
        var target = new AsciiFramebuffer(MAP_TILE, MAP_TILE);
        var gl = GlContext.Gl;
        var tilePixels = new byte[MAP_TILE * MAP_TILE * 3];

        try
        {
            gl.BindFramebuffer(FramebufferTarget.Framebuffer, target.Fbo);
            gl.Viewport(0, 0, MAP_TILE, MAP_TILE);

            for (int tileY = 0; tileY * MAP_TILE < height; tileY++)
            {
                for (int tileX = 0; tileX * MAP_TILE < width; tileX++)
                {
                    float tileLeft = left + tileX * tileUnits;
                    float tileTop = top - tileY * tileUnits;
                    var proj = Matrix4x4.CreateOrthographicOffCenter(tileLeft, tileLeft + tileUnits, tileTop - tileUnits, tileTop,
                        eyeDistance - radius - 1f, eyeDistance + radius + 1f);

                    RenderMapTile(view, proj, settings);
                    ReadTileInto(image, tilePixels, tileX * MAP_TILE, tileY * MAP_TILE);
                }
            }
        }
        finally
        {
            gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
            gl.Viewport(0, 0, (uint)windowWidth, (uint)windowHeight);
            target.Dispose();
        }

        Screenshots.SaveAsync(image, path);
    }

    /// <summary>The opaque, lava and water passes of RenderFrame, lit at noon with fog pushed out of range</summary>
    private void RenderMapTile(Matrix4x4 view, Matrix4x4 proj, WorldGenSettings settings)
    {
        var gl = GlContext.Gl;
        var (sunlightLevel, dayFactor) = LightingFor(settings, MAP_TIME_OF_DAY);
        float lightAngle = settings.IsNether ? MathF.PI * 0.5f : MAP_TIME_OF_DAY * MathF.PI * 2f;
        var sky = settings.DaySkyColor * dayFactor;

        gl.ClearColor(sky.X, sky.Y, sky.Z, 1f);
        gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        gl.Enable(EnableCap.DepthTest);
        gl.Enable(EnableCap.CullFace);
        gl.Disable(EnableCap.Blend);
        gl.DepthMask(true);

        mWorldShader.Use();
        mWorldShader.SetVector2("uSnapGrid", Vector2.Zero);
        mWorldShader.SetInt("uAffine", 0);
        mWorldShader.SetMatrix4("model", Matrix4x4.Identity);
        mWorldShader.SetMatrix4("view", view);
        mWorldShader.SetMatrix4("projection", proj);
        mWorldShader.SetVector3("lightDir", Vector3.Normalize(new Vector3(-MathF.Cos(lightAngle), -MathF.Sin(lightAngle), -0.3f)));
        mWorldShader.SetVector3("lightColor", GetSunColor(dayFactor));
        mWorldShader.SetFloat("ambientStrength", 0.08f + dayFactor * 0.22f);
        mWorldShader.SetFloat("sunlightLevel", sunlightLevel);
        mWorldShader.SetVector3("ambientFloor", settings.IsNether ? new Vector3(.20f, .12f, .10f) : Vector3.Zero);
        mWorldShader.SetVector3("fogColor", sky);
        mWorldShader.SetFloat("fogStart", 1e6f);
        mWorldShader.SetFloat("fogEnd", 2e6f);
        mWorldShader.SetVector3("dynamicLightViewPos", Vector3.Zero);
        mWorldShader.SetVector3("dynamicLightColor", Vector3.Zero);
        mWorldShader.SetFloat("dynamicLightRadius", 0f);
        mWorldShader.SetInt("fluidType", 0);
        mWorldShader.SetFloat("uTime", mFluidAnimTime);
        mWorldTexture.Use(TextureUnit.Texture0);
        mWorldShader.SetInt("blockTexture", 0);
        mWorldShader.SetInt("disableAtlasEffects", 0);
        mWorldShader.SetFloat("alphaOverride", 0f);
        mWorldShader.SetFloat("depthNudge", 0f);

        mWorld!.RenderAll();

        gl.Disable(EnableCap.CullFace);
        mWorldShader.SetFloat("depthNudge", 0.015f);
        mWorld.RenderAllLava();

        gl.Enable(EnableCap.Blend);
        gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        mWorldShader.SetFloat("alphaOverride", 0.7f);
        gl.ColorMask(false, false, false, false);
        mWorld.RenderAllTransparent();
        gl.ColorMask(true, true, true, true);
        mWorld.RenderAllTransparent();

        gl.Disable(EnableCap.Blend);
        gl.Enable(EnableCap.CullFace);
        mWorldShader.SetFloat("alphaOverride", 0f);
        mWorldShader.SetFloat("depthNudge", 0f);
    }

    private static unsafe void ReadTileInto(Image<Rgb24> image, byte[] tilePixels, int x, int y)
    {
        var gl = GlContext.Gl;
        gl.PixelStore(PixelStoreParameter.PackAlignment, 1);
        fixed (byte* p = tilePixels)
        {
            gl.ReadPixels(0, 0, MAP_TILE, MAP_TILE, PixelFormat.Rgb, PixelType.UnsignedByte, p);
        }

        int columns = Math.Min(MAP_TILE, image.Width - x);
        int rows = Math.Min(MAP_TILE, image.Height - y);
        image.ProcessPixelRows(access =>
        {
            for (int r = 0; r < rows; r++)
            {
                var source = tilePixels.AsSpan((MAP_TILE - 1 - r) * MAP_TILE * 3, columns * 3);
                source.CopyTo(MemoryMarshal.AsBytes(access.GetRowSpan(y + r).Slice(x, columns)));
            }
        });
    }
}
