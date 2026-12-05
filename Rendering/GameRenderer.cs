using System;
using System.Linq;
using ImGuiNET;
using Silk.NET.OpenGL;
using DCI.Audio;
using DCI.BlockEntities;
using DCI.Core;
using DCI.GameEntity;
using DCI.Items;
using DCI.Particles;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Terrain.Blocks.Food;
using DCI.Terrain.Blocks.Interaction;
using DCI.Terrain.Blocks.Voltite;
using DCI.UI;
using DCI.Utils;

namespace DCI.Rendering;

/// <summary>Runs every world draw call for a play session in a set order (see RenderFrame).</summary>
public partial class GameRenderer : IDisposable
{
    private SkyRenderer mSkyRenderer = null!;

    private CloudRenderer mCloudRenderer = null!;
    private WeatherRenderer mWeatherRenderer = null!;
    private readonly Game mGame;
    private readonly RainSounds mRainSounds = new();

    public GameRenderer(Game game) => mGame = game;
    private SignBlockRenderer mSignBlockRenderer = null!;
    private SignTextRenderer mSignTextRenderer = null!;
    private BlobShadowRenderer mBlobShadowRenderer = null!;
    private SpawnerMobRenderer mSpawnerMobRenderer = null!;
    private Crosshair mCrosshair = null!;
    private VignetteRenderer mVignette = null!;
    private BlockHighlight mBlockHighlight = null!;
    private BlockBreakOverlay mBlockBreakOverlay = null!;
    private Texture mBreakTexture = null!;
    private Texture mPumpkinTexture = null!;
    private PaintingRenderer mPaintingRenderer = null!;

    public Texture ParticleTexture => mParticleTexture;

    public bool HideUi;

    private Shader mWorldShader = null!;

    private Texture mWorldTexture = null!;
    private Texture mPaintingsTexture = null!;
    private ParticleSystem mParticleSystem = null!;
    private Texture mParticleTexture = null!;
    private Texture mWaterOverlayTexture = null!;

    private float mEyeBrightness = 1f;

    private float mFluidAnimTime;

    private World? mWorld;

    private Player? mPlayer;
    private TickSystem? mTickSystem;
    private PlayerArm? mPlayerArm;
    private Hotbar? mHotbar;
    private HudScreen? mHudScreen;

    private bool mIsDisposed;

    private float mStormBlend;

    private static readonly Vector3 StormGray = new(.35f, .37f, .40f);
    private static readonly Vector3 EntityLightDir = Vector3.Normalize(new Vector3(0.2f, -1f, -0.7f));
    internal const float FOG_START = 0.25f, FOG_END = 1.0f;

    private static Vector3 FogAt(WorldGenSettings settings, float day) =>
        settings.DayFogColor * new Vector3(day * 0.94f + 0.06f, day * 0.94f + 0.06f, day * 0.91f + 0.09f);

    private static Vector3 DistanceFogAt(WorldGenSettings settings, float day) =>
        Vector3.Lerp(FogAt(settings, day), settings.DaySkyColor * day,
            1f - MathF.Pow(1f / (4 - GameSettings.RenderDistanceStep), 0.25f));

    private const float NETHER_GLOW = 0.65f;

    private float mVoidFogEnd = 400f;

    private float mVoidDarkness = 1f;

    private (float sun, float day) LightingFor(WorldGenSettings settings, float timeOfDay)
    {
        if (settings.IsNether)
            return (1f, NETHER_GLOW);

        int darkening = DayCycle.SkyDarkening(timeOfDay, rain: mStormBlend);
        return ((DCI.Terrain.Chunk.MAX_LIGHT - darkening) / (float)DCI.Terrain.Chunk.MAX_LIGHT,
            DayCycle.SkyBrightness(timeOfDay));
    }

    public void Init(Shader worldShader, Texture worldTexture, Texture paintingsTexture, ParticleSystem particles)
    {
        mWorldShader = worldShader;
        mWorldTexture = worldTexture;
        mParticleTexture = Texture.LoadFromFile("Resources/particles.png");
        mWaterOverlayTexture = Texture.LoadFromFile("Resources/Misc/water.png", repeat: true);
        mPaintingsTexture = paintingsTexture;
        mParticleSystem = particles;

        mSkyRenderer = new SkyRenderer();
        mSkyRenderer.Init();
        mCloudRenderer = new CloudRenderer();
        mCloudRenderer.Init();
        mWeatherRenderer = new WeatherRenderer();
        mWeatherRenderer.Init();
        mSignBlockRenderer = new SignBlockRenderer();
        mSignBlockRenderer.Init();
        mSignTextRenderer = new SignTextRenderer();
        mSignTextRenderer.Init();
        mBlobShadowRenderer = new BlobShadowRenderer();
        mSpawnerMobRenderer = new SpawnerMobRenderer();
        mCrosshair = new Crosshair();

        mVignette = new VignetteRenderer();

        mBlockHighlight = new BlockHighlight();
        mBlockBreakOverlay = new BlockBreakOverlay();
        mBreakTexture = Texture.LoadFromFile("Resources/break.png");
        mPumpkinTexture = Texture.LoadFromFile("Resources/Misc/pumpkinblur.png");
        mPaintingRenderer = new PaintingRenderer();
        mPaintingRenderer.Init();
    }

    internal void SetSession(World world, Player player, TickSystem tickSystem, PlayerArm? arm, Hotbar hotbar,
        HudScreen hud)
    {
        mWorld = world;
        mPlayer = player;
        mTickSystem = tickSystem;
        mPlayerArm = arm;
        mHotbar = hotbar;
        mHudScreen = hud;
    }

    public void ClearSession()
    {
        mWorld = null;
        mPlayer = null;
        mTickSystem = null;
        mPlayerArm = null;
        mHotbar = null;
        mHudScreen = null;
        HideUi = false;
    }

    public void TickClouds()
    {
        mCloudRenderer?.Tick();
        mWeatherRenderer?.Tick(TickSystem.TICK_DURATION);

        if (LightningBoltEntity.SkyFlashTicks > 0)
            LightningBoltEntity.SkyFlashTicks--;

        if (mWorld != null && mPlayer != null)
        {
            mRainSounds.Tick(mGame.AudioManager, mWorld, mPlayer.Camera.Position,
                Math.Clamp(mStormBlend / 0.5f, 0f, 1f));
        }

        // Wrapped so a long session doesn't erode the float's precision into a visible stutter
        mFluidAnimTime = (mFluidAnimTime + TickSystem.TICK_DURATION) % 3600f;
    }

    public void ResetCloudOffset() => mCloudRenderer?.ResetOffset();

    public void ReloadClouds() => mCloudRenderer?.ReloadCells();

    /// <summary>Draws one frame of the world in pipeline order; does nothing without a session.</summary>
    public void RenderFrame(float dt, float timeOfDay, WorldGenSettings settings)
    {
        if (mWorld == null || mPlayer == null) return;

        float target = WeatherSystem.StormBlendFactor();
        float maxStep = dt / 2f;
        mStormBlend += Math.Clamp(target - mStormBlend, -maxStep, maxStep);
        UpdateVoidFog(settings, dt);

        UpdateThirdPersonDistance();

        var view = mPlayer.Camera.GetViewMatrix();
        var proj = mPlayer.Camera.GetProjectionMatrix();

        // Draw order: sky, opaque terrain and lava, entities, particles, water, weather, hand
        using (RenderDiag.Time("sky"))
        {
            if (!RenderDiag.Skip("sky"))
            {
                RenderSky(view, proj, timeOfDay, settings);
            }
        }
        if (!settings.IsNether && GameSettings.EnableClouds)
        {
            using (RenderDiag.Time("clouds"))
            {
                if (!RenderDiag.Skip("clouds"))
                {
                    RenderClouds(view, proj, timeOfDay, settings);
                }
            }
        }

        SetupWorldShader(view, proj, timeOfDay, settings);
        using (RenderDiag.Time("opaque"))
        {
            if (!RenderDiag.Skip("opaque"))
            {
                mWorldShader.SetFloat("alphaOverride", 0f);
                mWorldShader.SetFloat("depthNudge", 0f);
                mWorld.Render(mPlayer.Camera);
                RenderMovingBlocks();
            }
        }

        using (RenderDiag.Time("lava"))
        {
            if (!RenderDiag.Skip("lava"))
            {
                RenderLava();
            }
        }

        using (RenderDiag.Time("signs"))
        {
            if (!RenderDiag.Skip("signs"))
            {
                mSignBlockRenderer.Render(mWorld!, mWorldShader, mWorldTexture);
                mSignTextRenderer.Render(mWorld!, BlockEntityManager.AllSigns, mPlayer.Camera, view * proj);
            }
        }

        using (RenderDiag.Time("shadows"))
        {
            if (!RenderDiag.Skip("shadows"))
            {
                RenderShadows(view, proj);
            }
        }
        using (RenderDiag.Time("entities"))
        {
            if (!RenderDiag.Skip("entities"))
            {
                RenderEntities(view, proj);
            }
        }
        using (RenderDiag.Time("paintings"))
        {
            if (!RenderDiag.Skip("paintings"))
            {
                RenderPaintings(view, proj);
            }
        }
        using (RenderDiag.Time("particles"))
        {
            if (!RenderDiag.Skip("particles"))
            {
                RenderParticles(view, proj);
            }
        }

        // Underwater the selection box draws before the water, otherwise after it
        if (mPlayer.IsUnderWater)
        {
            using (RenderDiag.Time("highlight"))
            {
                if (!RenderDiag.Skip("highlight"))
                {
                    RenderBlockHighlight(view, proj);
                }
            }
        }

        // Entities and particles bind other shaders, so the world shader's uniforms are set again
        SetupWorldShader(view, proj, timeOfDay, settings);
        RenderWater();

        using (RenderDiag.Time("weather"))
        {
            if (!RenderDiag.Skip("weather"))
            {
                RenderWeather(view, proj, dt, timeOfDay, settings);
            }
        }
        if (!mPlayer.IsUnderWater)
        {
            using (RenderDiag.Time("highlight"))
            {
                if (!RenderDiag.Skip("highlight"))
                {
                    RenderBlockHighlight(view, proj);
                }
            }
        }

        using (RenderDiag.Time("arm"))
        {
            if (!mPlayer.Camera.IsThirdPerson && !HideUi && !RenderDiag.Skip("arm"))
            {
                mPlayerArm?.Render(mWorld!, mPlayer.Camera, mHotbar?.GetSelectedStack(), dt);
            }
        }

        using (RenderDiag.Time("vignette"))
        {
            if (GameSettings.UseFancyGraphics && !RenderDiag.Skip("vignette"))
            {
                RenderVignette(dt, timeOfDay, settings);
            }
        }

        // Same curve as LightCurve in fragment.glsl
        mEyeBrightness = 0.05f + 0.95f * MathF.Pow(EyeLight(timeOfDay, settings), 2.4f);

        using (RenderDiag.Time("hud"))
        {
            if (!RenderDiag.Skip("hud"))
            {
                RenderHud();
            }
        }
    }

    private void RenderVignette(float dt, float timeOfDay, WorldGenSettings settings)
        => mVignette.Render(EyeLight(timeOfDay, settings), dt);

    public void RenderHudOverlay()
    {
        if (mHudScreen == null || mHotbar == null || mPlayer == null) return;
        var display = ImGui.GetIO().DisplaySize;
        if (!HideUi && !mPlayer.Camera.IsThirdPerson && mGame.PlayerInventory?.GetArmorSlot(ArmorSlot.Head) is
                { IsBlock: true, Block: BlockType.Pumpkin })
        {
            ImGui.GetBackgroundDrawList().AddImage(new IntPtr(mPumpkinTexture.Handle), System.Numerics.Vector2.Zero,
                display,
                new System.Numerics.Vector2(0f, 1f), new System.Numerics.Vector2(1f, 0f));
        }

        if (!HideUi && !mPlayer.Camera.IsThirdPerson && mPlayer.IsUnderWater)
        {
            RenderWaterOverlay(display);
        }

        if (!HideUi)
        {
            mHudScreen.Render(
                mHotbar.GetHotbarX(display.X),
                mHotbar.GetHotbarY(display.Y),
                mHotbar.HotbarWidth);
        }

        if (mPlayer.IsOnFire)
        {
            RenderFireOverlay(display);
        }

        float portal = mPlayer.PortalTimeAt(mTickSystem!.GetPartialTick());
        if (portal > 0f)
        {
            RenderPortalOverlay(display, portal < 1f ? portal * portal * portal * portal * .8f + .2f : 1f);
        }
    }

    private void RenderSky(Matrix4x4 view, Matrix4x4 proj, float timeOfDay, WorldGenSettings settings)
    {
        var (_, dayFactor) = LightingFor(settings, timeOfDay);

        mSkyRenderer.Render(mPlayer!.Position, timeOfDay, settings, dayFactor, mStormBlend, view, proj);
    }

    private void RenderWeather(Matrix4x4 view, Matrix4x4 proj, float dt, float timeOfDay, WorldGenSettings settings)
    {
        var (_, dayFactor) = LightingFor(settings, timeOfDay);

        mWeatherRenderer.Render(mWorld!, mPlayer!.Position, mPlayer!.Camera.Right, mStormBlend, dayFactor,
            mParticleSystem, dt, view, proj);
    }

    public (float stormBlend, int checkedCols, int drawnCols, int precipMisses, int roofedMisses)
        GetWeatherDebugInfo() =>
        (mStormBlend, mWeatherRenderer.LastColumnsChecked, mWeatherRenderer.LastColumnsDrawn,
            mWeatherRenderer.LastPrecipMisses, mWeatherRenderer.LastRoofedMisses);

    private void RenderClouds(Matrix4x4 view, Matrix4x4 proj, float timeOfDay, WorldGenSettings settings)
    {
        var (_, dayFactor) = LightingFor(settings, timeOfDay);

        float partialTick = mTickSystem!.GetPartialTick();
        float fogDist = mPlayer!.Camera.RenderDistance * (1f - 0.4f * mStormBlend);

        Vector3 fogColor =
            LightningBoltEntity.FlashSky(Vector3.Lerp(DistanceFogAt(settings, dayFactor), StormGray, mStormBlend));

        mCloudRenderer.Render(mPlayer.Position, settings, dayFactor, partialTick, fogColor, fogDist, view, proj);
    }

    /// <summary>Sets the world shader's lighting, fog and clear colour (tinted when the camera is in water or lava)</summary>
    private void SetupWorldShader(Matrix4x4 view, Matrix4x4 proj, float timeOfDay, WorldGenSettings settings)
    {
        var (sunlightLevel, dayFactor) = LightingFor(settings, timeOfDay);

        // A small Z bias keeps the sun from going perfectly horizontal; the Nether's light is pinned overhead
        float lightAngle = settings.IsNether ? MathF.PI * 0.5f : timeOfDay * MathF.PI * 2f;
        Vector3 lightDir = Vector3.Normalize(new Vector3(-MathF.Cos(lightAngle), -MathF.Sin(lightAngle), -0.3f));
        Vector3 lightColor = GetSunColor(dayFactor);
        Vector3 skyColor = settings.DaySkyColor * dayFactor;
        Vector3 fogColor = DistanceFogAt(settings, dayFactor);

        skyColor = Vector3.Lerp(skyColor, StormGray, mStormBlend);
        fogColor = Vector3.Lerp(fogColor, StormGray, mStormBlend);
        float ambientStrength = 0.08f + dayFactor * 0.22f;

        skyColor = LightningBoltEntity.FlashSky(Vector3.Lerp(skyColor, StormGray, mStormBlend));
        fogColor = LightningBoltEntity.FlashSky(Vector3.Lerp(fogColor, StormGray, mStormBlend));

        Entity.LightDir = EntityLightDir;
        Entity.AmbientStrength = 0.4f;
        Entity.SunlightLevel = sunlightLevel;

        float fogDist = mPlayer!.Camera.RenderDistance * (1f - 0.4f * mStormBlend);

        mWorldShader.Use();
        mWorldShader.SetVector2("uSnapGrid", PostEffects.SnapGrid);
        mWorldShader.SetInt("uAffine", PostEffects.UseAffine ? 1 : 0);
        mWorldShader.SetMatrix4("model", Matrix4x4.Identity);
        mWorldShader.SetMatrix4("view", view);
        mWorldShader.SetMatrix4("projection", proj);
        mWorldShader.SetVector3("lightDir", lightDir);
        mWorldShader.SetVector3("lightColor", lightColor);
        mWorldShader.SetFloat("ambientStrength", ambientStrength);
        mWorldShader.SetFloat("sunlightLevel", sunlightLevel);
        mWorldShader.SetVector3("ambientFloor", settings.IsNether ? new Vector3(.20f, .12f, .10f) : Vector3.Zero);
        mWorldShader.SetVector3("fogColor", fogColor);

        Vector3 dynLightColor = Vector3.Zero;
        Vector3 dynLightViewPos = Vector3.Zero;
        float dynLightRadius = 0f;

        var heldStack = GameSettings.UseDynamicLighting ? mGame.Hotbar?.GetSelectedStack() : null;
        if (heldStack is { IsBlock: true } stack)
        {
            var heldBlock = BlockRegistry.Get(stack.Block);
            if (heldBlock.LightEmission > 0)
            {
                Vector3 handWorldPos = mPlayer!.Camera.Position;
                /*
                 + mPlayer.Camera.Front * 0.4f
                   + mPlayer.Camera.Right * 0.25f
                   - Vector3.UnitY * 0.3f;
                 */

                dynLightViewPos = Vector3.Transform(handWorldPos, view);
                dynLightColor = heldBlock.LightEmissionColor * (heldBlock.LightEmission / 15f);
                dynLightRadius = 4f + heldBlock.LightEmission * 0.5f;
            }
        }

        mWorldShader.SetVector3("dynamicLightViewPos", dynLightViewPos);
        mWorldShader.SetVector3("dynamicLightColor", dynLightColor);
        mWorldShader.SetFloat("dynamicLightRadius", dynLightRadius);

        var gl = GlContext.Gl;
        if (mPlayer.IsUnderWater)
        {
            SetFog(2.0f, fogDist - 5f, new Vector3(.05f, .1f, .3f));
            gl.ClearColor(.05f, .1f, .3f, 1.0f);
        }
        else if (mPlayer.IsUnderLava)
        {
            SetFog(0.5f, 3.0f, new Vector3(.4f, .1f, .05f));
            gl.ClearColor(.4f, .1f, .05f, 1.0f);
        }
        else
        {
            bool hell = settings.IsNether;
            float start = hell ? 0f : fogDist * FOG_START;
            float end = fogDist * (hell ? .8f : FOG_END);

            // Void fog only ever brings the fog nearer, never pushes it out
            if (mVoidFogEnd < end)
            {
                end = mVoidFogEnd;
                start = end * .8f;
                fogColor *= mVoidDarkness;
                // Whatever shows past the fog is the fog
                skyColor = fogColor;
            }

            SetFog(start, end, fogColor);
            gl.ClearColor(skyColor.X, skyColor.Y, skyColor.Z, 1.0f);
        }

        // Tells the shader which fluid tint/distortion to apply to the screen: 0=none, 1=water, 2=lava
        int fluidType = mPlayer.IsUnderWater ? 1 : mPlayer.IsUnderLava ? 2 : 0;
        mWorldShader.SetInt("fluidType", fluidType);

        mWorldShader.SetFloat("uTime", mFluidAnimTime);

        mWorldTexture.Use(TextureUnit.Texture0);
        mWorldShader.SetInt("blockTexture", 0);
        mWorldShader.SetInt("disableAtlasEffects", 0);

        mWorldShader.SetFloat("alphaOverride", 0.0f);
        mWorldShader.SetFloat("depthNudge", 0.0f);
    }

    /// <summary>Lava is opaque with full depth write; culling stays off since a sloped flow face can point away from the camera</summary>
    private void RenderLava()
    {
        var gl = GlContext.Gl;
        gl.Disable(EnableCap.CullFace);
        mWorldShader.SetFloat("alphaOverride", 0.0f);
        mWorldShader.SetFloat("depthNudge", 0.015f);
        mWorld!.RenderLava(mPlayer!.Camera);
        gl.Enable(EnableCap.CullFace);
        mWorldShader.SetFloat("depthNudge", 0.0f);
    }

    private void RenderMovingBlocks()
    {
        // RenderEntities sets this later in the frame; reading last frame's value makes the slide hitch
        Entity.PartialTick = mTickSystem!.GetPartialTick();

        bool any = false;
        foreach (var entity in mWorld!.Entities)
        {
            if (entity is not SlidingBlockEntity sliding ||
                !sliding.TryGetMesh(out uint vao, out int count, out var offset))
                continue;

            mWorldShader.SetMatrix4("model", Matrix4x4.CreateTranslation(offset));
            RenderBackend.Current.DrawChunkMesh(vao, count);
            any = true;
        }

        if (any)
        {
            mWorldShader.SetMatrix4("model", Matrix4x4.Identity);
        }
    }

    /// <summary>Water in two passes: depth only first so back faces can't draw over front ones, then colour</summary>
    private void RenderWater()
    {
        if (RenderDiag.Skip("water")) return;
        var gl = GlContext.Gl;
        gl.Enable(EnableCap.Blend);
        gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        gl.DepthMask(true);
        gl.Disable(EnableCap.CullFace);
        mWorldShader.SetFloat("alphaOverride", 0.7f);
        mWorldShader.SetFloat("depthNudge", 0.015f);

        if (GameSettings.UseFancyGraphics && !RenderDiag.Skip("waterprepass"))
        {
            using (RenderDiag.Time("waterprepass"))
            {
                gl.ColorMask(false, false, false, false);
                mWorld!.RenderTransparent(mPlayer!.Camera);
                gl.ColorMask(true, true, true, true);
            }
        }

        using (RenderDiag.Time("water"))
        {
            mWorld!.RenderTransparent(mPlayer!.Camera);
        }

        gl.Enable(EnableCap.CullFace);
        gl.DepthMask(true);
        gl.Disable(EnableCap.Blend);
        mWorldShader.SetFloat("alphaOverride", 0.0f);
        mWorldShader.SetFloat("depthNudge", 0.0f);
    }

    private static Vector3 GetSunColor(float dayFactor)
    {
        if (dayFactor > 0.5f)
            return Vector3.Lerp(new Vector3(1f, 0.6f, 0.3f), new Vector3(1f, 1f, 0.95f), (dayFactor - 0.5f) * 2f);
        return Vector3.Lerp(new Vector3(0.3f, 0.3f, 0.5f), new Vector3(1f, 0.6f, 0.3f), dayFactor * 2f);
    }

    private void RenderShadows(Matrix4x4 view, Matrix4x4 proj)
    {
        // Shadows follow RenderPosition, which needs this frame's partial tick
        Entity.PartialTick = mTickSystem!.GetPartialTick();
        var allEntities = mWorld!.Entities.Append(mPlayer!);
        mBlobShadowRenderer.Render(allEntities, mWorld, view, proj, mPlayer.Camera.Position);
    }

    private void RenderEntities(Matrix4x4 view, Matrix4x4 proj)
    {
        Entity.CameraPosition = mPlayer!.Camera.Position;
        Entity.PartialTick = mTickSystem!.GetPartialTick();
        mWorld!.RenderEntities(view, proj, mPlayer.Camera.Position, mPlayer.Camera.RenderDistance);
        mSpawnerMobRenderer.Render(mWorld, view, proj, mPlayer.Camera.Position);

        // The player is not in the world's entity list, so nothing else draws them
        if (mPlayer.Camera.IsThirdPerson)
        {
            mPlayer.ArmSwing = MathF.Max(0f, mPlayerArm?.SwingProgress ?? -1f);
            mPlayer.Render(mWorld!, view, proj);
        }
    }

    private void UpdateThirdPersonDistance()
    {
        var cam = mPlayer!.Camera;
        if (!cam.IsThirdPerson)
        {
            cam.ThirdPersonDistance = 0f;
            return;
        }

        float distance = Camera.THIRD_PERSON_DISTANCE;
        Vector3 back = cam.IsFrontView ? cam.Front : -cam.Front;

        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3(((i & 1) * 2 - 1) * 0.1f, ((i >> 1 & 1) * 2 - 1) * 0.1f,
                ((i >> 2 & 1) * 2 - 1) * 0.1f);
            var hit = mWorld!.RaycastBlocksOnly(cam.Position + corner, back, Camera.THIRD_PERSON_DISTANCE,
                solidOnly: true);

            if (hit.Type == RaycastHitType.Block && hit.Distance < distance)
                distance = hit.Distance;
        }

        cam.ThirdPersonDistance = distance;
    }

    private void RenderPaintings(Matrix4x4 view, Matrix4x4 proj)
    {
        var paintings = mWorld!.Entities.OfType<PaintingEntity>();
        mPaintingRenderer.Render(mWorld!, paintings, mPaintingsTexture, view, proj);
    }

    /// <summary>Depth writes are off for particles so they don't fight each other or hide what's behind them</summary>
    private void RenderParticles(Matrix4x4 view, Matrix4x4 proj)
    {
        GlContext.Gl.DepthMask(false);
        mParticleSystem.Render(view, proj, mWorldTexture, mGame.ItemTexture);
        mParticleSystem.RenderSmoke(view, proj, mParticleTexture);
        GlContext.Gl.DepthMask(true);
    }

    private void RenderBlockHighlight(Matrix4x4 view, Matrix4x4 proj)
    {
        var hit = mWorld!.Raycast(mPlayer!.Camera.Position, mPlayer.Camera.Front);

        if (hit.Type == RaycastHitType.Block)
        {
            var (boundsMin, boundsMax) = BlockRegistry.Get(hit.BlockType)
                .GetBounds(mWorld, hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z);
            mBlockHighlight.Render(hit.BlockPos, view, proj, boundsMin, boundsMax);
        }

        int breakStage = mPlayer.GetBreakStage();
        if (breakStage >= 0 && mPlayer.BreakingBlockPos.HasValue)
        {
            mBlockBreakOverlay.Render(mPlayer.BreakingBlockPos.Value, breakStage, view, proj, mBreakTexture);
        }
    }

    private void RenderHud()
    {
        if (HideUi)
            return;

        GlContext.Gl.Disable(EnableCap.DepthTest);
        mCrosshair.Render();
        GlContext.Gl.Enable(EnableCap.DepthTest);
    }

    private void RenderPortalOverlay(System.Numerics.Vector2 display, float alpha)
    {
        var uv = BlockRegistry.GetTopTexture(BlockType.NetherPortal);
        var uvMin = new System.Numerics.Vector2(uv.TopLeft.X, uv.BottomRight.Y);
        var uvMax = new System.Numerics.Vector2(uv.BottomRight.X, uv.TopLeft.Y);
        uint tint = ((uint)(alpha * 255f) << 24) | 0x00FFFFFFu;

        ImGui.GetBackgroundDrawList().AddImage(new IntPtr(mWorldTexture.Handle), System.Numerics.Vector2.Zero, display,
            uvMin, uvMax, tint);
    }

    private void RenderFireOverlay(System.Numerics.Vector2 display)
    {
        var fireUv = UvHelper.FromTileCoords(2, 9);
        // ImGui's UVs run top down and UvHelper's bottom up, so the Y components are swapped
        var uvMin = new System.Numerics.Vector2(fireUv.TopLeft.X, fireUv.BottomRight.Y);
        var uvMax = new System.Numerics.Vector2(fireUv.BottomRight.X, fireUv.TopLeft.Y);
        uint tint = 0x990066FF;

        ImGui.GetBackgroundDrawList().AddImage(
            new IntPtr(mWorldTexture.Handle),
            System.Numerics.Vector2.Zero,
            display,
            uvMin, uvMax,
            tint);
    }

    private void RenderWaterOverlay(System.Numerics.Vector2 display)
    {
        const float REPEATS = 4f;
        // Pitch is negated since ours grows looking up
        float du = -mPlayer!.Camera.Yaw / 64f, dv = -mPlayer.Camera.Pitch / 64f;

        uint b = (uint)(Math.Clamp(mEyeBrightness, 0f, 1f) * 255f);
        uint tint = 0x80000000u | b << 16 | b << 8 | b;

        // u runs right to left, mirroring the texture
        ImGui.GetBackgroundDrawList().AddImage(new IntPtr(mWaterOverlayTexture.Handle),
            System.Numerics.Vector2.Zero, display,
            new System.Numerics.Vector2(REPEATS + du, dv), new System.Numerics.Vector2(du, REPEATS + dv), tint);
    }

    private float EyeLight(float timeOfDay, WorldGenSettings settings)
    {
        var (sun, _) = LightingFor(settings, timeOfDay);
        var eye = mPlayer!.Camera.Position;
        int bx = (int)MathF.Floor(eye.X), by = (int)MathF.Floor(eye.Y), bz = (int)MathF.Floor(eye.Z);
        float sky = MathF.Max(mWorld!.GetSkyLight(bx, by, bz) / (float)Chunk.MAX_LIGHT - (1f - sun), 0f);
        float block = mWorld.GetBlockLight(bx, by, bz) / (float)Chunk.MAX_LIGHT;
        return MathF.Max(sky, block);
    }

    private void SetFog(float start, float end, Vector3 color)
    {
        mWorldShader.SetFloat("fogStart", start);
        mWorldShader.SetFloat("fogEnd", end);
        mWorldShader.SetVector3("fogColor", color);
        Entity.FogStart = start;
        Entity.FogEnd = end;
        Entity.FogColor = color;
    }

    private void UpdateVoidFog(WorldGenSettings settings, float dt)
    {
        var eye = mPlayer!.Camera.Position;
        float target = 400f, dark = 1f;

        if (!settings.IsNether && !GameContext.Current.IsCreative)
        {
            int sky = mWorld!.GetSkyLight((int)MathF.Floor(eye.X), (int)MathF.Floor(eye.Y), (int)MathF.Floor(eye.Z));
            float d = MathF.Max(sky / 16f + (eye.Y + 4f) / 32f, 0f);
            if (d < 1f)
                target = MathF.Max(100f * d * d, 5f);

            float y = Math.Clamp(eye.Y / 32f, 0f, 1f);
            dark = y * y;
        }

        // Eased, since sky light changes a whole level at a time and the fog would visibly jump
        float k = MathF.Min(1f, dt * 2f);
        mVoidFogEnd += (target - mVoidFogEnd) * k;
        mVoidDarkness += (dark - mVoidDarkness) * k;
    }

    public void Dispose()
    {
        if (mIsDisposed) return;
        mIsDisposed = true;

        mSkyRenderer?.Dispose();
        mCloudRenderer?.Dispose();
        mWeatherRenderer?.Dispose();
        mSignBlockRenderer?.Dispose();
        mSignTextRenderer?.Dispose();
        mBlobShadowRenderer?.Dispose();
        mSpawnerMobRenderer?.Dispose();
        mCrosshair?.Dispose();
        mVignette?.Dispose();
        mBlockHighlight?.Dispose();
        mBlockBreakOverlay?.Dispose();
        mBreakTexture?.Dispose();
        mPumpkinTexture?.Dispose();
        mPaintingRenderer?.Dispose();
        mParticleTexture.Dispose();
        mWaterOverlayTexture.Dispose();
    }
}