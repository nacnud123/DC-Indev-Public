using System.IO;
using Silk.NET.OpenGL;

using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Saving;
using Shader = DCI.Rendering.Shader;
using DCI.Terrain;
using DCI.Terrain.Blocks;
using DCI.Utils;

namespace DCI.GameEntity;

/// <summary>Renders the first person arm and held item (block, thick sprite or bare arm) with swing, equip dip and walk bob</summary>
public class PlayerArm
{
    private const string ARM_MODEL = "Resources/Entities/Player/PlayerArm/PlayerArm.obj";
    private const string ARM_TEXTURE = "Resources/Entities/Player/PlayerArm/Arm.png";

    private const float ARM_FOV = 70f;
    private const float ARM_SCALE = 2f;
    private const float BLOCK_SCALE = 0.35f;
    private const float ITEM_SCALE = 0.65f;

    private const float SWING_SPEED = 4f;

    private const float SWING_INWARD = 0.3f;
    private const float SWING_LIFT = 0.12f;
    private const float SWING_PUSH = 0.2f;
    private const float SWING_PITCH_DEG = 60f;
    private const float SWING_ROLL_DEG = 20f;
    private const float SWING_YAW_DEG = 15f;

    private static readonly Vector3 ArmCentre = new(0.03125f, 0.09375f, 0.03125f);
    private const float EQUIP_SPEED = 5f;
    private const float EQUIP_AMOUNT = 0.5f;

    private const float BOB_SPEED = 12f;
    private const float BOB_AMOUNT_Y = 0.025f;
    private const float BOB_AMOUNT_X = 0.012f;
    private const float BOB_TILT_DEG = 3f;

    private const float SHADE_TOP = 1.0f;
    private const float SHADE_BOTTOM = 0.5f;
    private const float SHADE_FRONT = 0.8f;
    private const float SHADE_BACK = 0.8f;
    private const float SHADE_RIGHT = 0.7f;
    private const float SHADE_LEFT = 0.7f;

    private const float THICK_DEPTH = 2.0f / 16f;

    private const string VERT_SHADER = "Shaders/PlayerArmVert.glsl";
    private const string FRAG_SHADER = "Shaders/PlayerArmFrag.glsl";

    private readonly EntityModel mArmModel;
    private readonly Texture mWorldTexture;
    private readonly Texture mItemTexture;
    private readonly Shader mShader;
    private readonly uint mVao, mVbo;

    private readonly byte[,] mItemAtlasAlpha;
    private readonly int mItemAtlasTilePixels;
    private readonly byte[,] mWorldAtlasAlpha;
    private readonly int mWorldAtlasTilePixels;

    private float mSwingProgress = -1f;
    private float mBobPhase;
    private bool mIsSwingRequested;

    private float mEquipProgress = -1f;
    private ItemStack? mDisplayedStack;
    private ItemStack? mPendingStack;

    private ItemStack? mCachedStack;
    private TextureCoords mCachedItemCoords;
    private float[]? mCachedMesh;

    private float mItemRotZ = 65f;
    private float mItemRotX = 6f;
    private float mItemRotY = -105f;
    private float mItemTransX = 0.805f;
    private float mItemTransY = -0.3f;
    private float mItemTransZ = -0.85f;

    private float mBlockRotZ = -0.905f;
    private float mBlockRotY = 39f;
    private float mBlockRotX = 29f;
    private float mBlockTransX = 0.492f;
    private float mBlockTransY = -0.412f;
    private float mBlockTransZ = -0.714f;

    private float mDecoRotZ = -2f;
    private float mDecoRotX = 6f;
    private float mDecoRotY = -105f;
    private float mDecoTransX = 0.805f;
    private float mDecoTransY = -0.468f;
    private float mDecoTransZ = -0.85f;
    
    private Camera mCamera = null!;
    private World mWorld = null!;

    private readonly record struct FrameAnim(
        float BobX,
        float BobY,
        float BobTilt,
        float SwingX,
        float SwingY,
        float SwingZ,
        Matrix4x4 SwingTurn,
        float EquipDip);

    public PlayerArm(Texture worldTexture, Texture itemTexture)
    {
        mArmModel = EntityModel.Load(ARM_MODEL, ARM_TEXTURE);

        mWorldTexture = worldTexture;
        mItemTexture = itemTexture;
        mShader = new Shader(File.ReadAllText(VERT_SHADER), File.ReadAllText(FRAG_SHADER));

        var gl = GlContext.Gl;
        mVao = gl.GenVertexArray();
        mVbo = gl.GenBuffer();
        gl.BindVertexArray(mVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVbo);
        gl.VertexAttribPointer(0, 3, GLEnum.Float, false, (uint)(6 * sizeof(float)), 0);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(1, 2, GLEnum.Float, false, (uint)(6 * sizeof(float)), (nint)(3 * sizeof(float)));
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(2, 1, GLEnum.Float, false, (uint)(6 * sizeof(float)), (nint)(5 * sizeof(float)));
        gl.EnableVertexAttribArray(2);
        gl.BindVertexArray(0);

        (mItemAtlasAlpha, mItemAtlasTilePixels) = RenderBackend.Current.GetAtlasAlpha(itemAtlas: true)!.Value;
        (mWorldAtlasAlpha, mWorldAtlasTilePixels) = RenderBackend.Current.GetAtlasAlpha(itemAtlas: false)!.Value;
    }

    public void TriggerSwing() => mIsSwingRequested = true;

    public float SwingProgress => mSwingProgress;

    public void Update(float deltaTime, float horizontalSpeed)
    {
        if (mSwingProgress >= 0f)
        {
            mSwingProgress += deltaTime * SWING_SPEED;

            if (mSwingProgress >= 1f)
                mSwingProgress = mIsSwingRequested ? 0f : -1f;
        }
        else if (mIsSwingRequested)
        {
            mSwingProgress = 0f;
        }

        mIsSwingRequested = false;

        // With view bobbing off the hand holds still too
        if (!GameSettings.UseViewBobbing)
            mBobPhase = 0f;
        else if (horizontalSpeed > 0.1f)
            mBobPhase += deltaTime * BOB_SPEED;
    }

    private FrameAnim ComputeFrameAnim()
    {
        float bobY = MathF.Abs(MathF.Sin(mBobPhase)) * BOB_AMOUNT_Y;
        float bobX = MathF.Sin(mBobPhase) * BOB_AMOUNT_X;
        float bobTilt = MathF.Sin(mBobPhase) * BOB_TILT_DEG;
        float equipDip = mEquipProgress >= 0f ? MathF.Sin(mEquipProgress * MathF.PI) * EQUIP_AMOUNT : 0f;

        float swingX = 0f, swingY = 0f, swingZ = 0f;
        var swingTurn = Matrix4x4.Identity;

        if (mSwingProgress >= 0f)
        {
            float t = mSwingProgress;

            // Out fast and back slow; the lift peaks early then dips below rest, the turn trails behind
            float snap = MathF.Sin(MathF.Sqrt(t) * MathF.PI);
            float lift = MathF.Sin(MathF.Sqrt(t) * MathF.Tau);
            float late = MathF.Sin(t * t * MathF.PI);

            swingX = -SWING_INWARD * snap;
            swingY = SWING_LIFT * lift;
            swingZ = -SWING_PUSH * MathF.Sin(t * MathF.PI);
            swingTurn = Matrix4x4.CreateRotationY(float.DegreesToRadians(-SWING_YAW_DEG * late))
                        * Matrix4x4.CreateRotationZ(float.DegreesToRadians(SWING_ROLL_DEG * snap))
                        * Matrix4x4.CreateRotationX(float.DegreesToRadians(-SWING_PITCH_DEG * snap));
        }

        return new FrameAnim(bobX, bobY + equipDip, bobTilt, swingX, swingY, swingZ, swingTurn, equipDip);
    }

    private void AdvanceEquip(float deltaTime)
    {
        if (mEquipProgress < 0f)
            return;

        mEquipProgress += deltaTime * EQUIP_SPEED;

        if (mEquipProgress >= 0.5f && mDisplayedStack != mPendingStack)
            mDisplayedStack = mPendingStack;

        if (mEquipProgress >= 1f)
            mEquipProgress = -1f;
    }

    /// <summary>Also runs the equip animation, since Update only runs while playing and the held stack can change in any screen</summary>
    public void Render(World world, Camera camera, ItemStack? heldStack, float deltaTime)
    {
        mCamera = camera;
        mWorld = world;
        
        Matrix4x4 proj =
            Matrix4x4.CreatePerspectiveFieldOfView(float.DegreesToRadians(ARM_FOV), camera.AspectRatio, 0.05f, 10f);

        GlContext.Gl.Clear(ClearBufferMask.DepthBufferBit);

        int bx = (int)MathF.Floor(camera.Position.X);
        int by = (int)MathF.Floor(camera.Position.Y);
        int bz = (int)MathF.Floor(camera.Position.Z);

        float skyLight = world.GetSkyLight(bx, by, bz) / (float)Chunk.MAX_LIGHT;
        float blockLight = world.GetBlockLight(bx, by, bz) / (float)Chunk.MAX_LIGHT;

        if (heldStack != mDisplayedStack && heldStack != mPendingStack)
        {
            mPendingStack = heldStack;
            mEquipProgress = 0f;
        }

        AdvanceEquip(deltaTime);

        var anim = ComputeFrameAnim();

        if (mDisplayedStack.HasValue)
        {
            var stack = mDisplayedStack.Value;

            if (stack.IsBlock)
            {
                RenderHeldBlock(stack.Block, stack.Metadata, proj, anim, skyLight, blockLight);
            }
            else
            {
                RenderHeldItem(stack, proj, anim, skyLight, blockLight, camera.Pitch);
            }
        }
        else
        {
            RenderArm(proj, anim, skyLight, blockLight);
        }
    }

    private void RenderArm(Matrix4x4 proj, FrameAnim a, float skyLight, float blockLight)
    {
        GlRenderBackend.Active.EntityShader.Use();
        GlRenderBackend.Active.EntityShader.SetVector3("lightDir", Entity.LightDir);
        GlRenderBackend.Active.EntityShader.SetFloat("ambientStrength", Entity.AmbientStrength);
        GlRenderBackend.Active.EntityShader.SetFloat("sunlightLevel", Entity.SunlightLevel);
        GlRenderBackend.Active.EntityShader.SetFloat("skyLight", skyLight);
        GlRenderBackend.Active.EntityShader.SetFloat("blockLight", blockLight);
        GlRenderBackend.Active.EntityShader.SetFloat("uHitFlash", 0f);
        GlRenderBackend.Active.EntityShader.SetFloat("uHurt", 0f);
        // The hand is at the camera, so never fogged; left unset it kept the last mob's fog and flashed
        GlRenderBackend.Active.EntityShader.SetFloat("uFog", 0f);

        // Flipped end over end so the hand reaches into view, then shifted back one arm width to its old spot
        Matrix4x4 transform =
            Matrix4x4.CreateTranslation(-ArmCentre)
            * Matrix4x4.CreateRotationZ(MathF.PI)
            * Matrix4x4.CreateTranslation(ArmCentre)
            * Matrix4x4.CreateTranslation(-0.0625f, 0f, -0.0625f)
            * Matrix4x4.CreateScale(ARM_SCALE)
            * Matrix4x4.CreateRotationX(float.DegreesToRadians(-60f))
            * Matrix4x4.CreateRotationY(float.DegreesToRadians(10f))
            * a.SwingTurn
            * Matrix4x4.CreateTranslation(0.4f + a.BobX + a.SwingX, -0.45f + a.SwingY - a.BobY, -0.3f + a.SwingZ)
            * Matrix4x4.CreateRotationZ(float.DegreesToRadians(a.BobTilt));

        GlRenderBackend.Active.EntityShader.SetMatrix4("mvp", transform * proj);
        mArmModel.Texture.Use(TextureUnit.Texture0);
        GlContext.Gl.BindVertexArray(mArmModel.Vao);
        GlContext.Gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)mArmModel.VertexCount);
    }

    private void RenderHeldBlock(BlockType blockType, byte metadata, Matrix4x4 proj, FrameAnim a,
        float skyLight, float blockLight)
    {
        var key = ItemStack.FromBlock(blockType, 1, metadata);
        if (mCachedStack != key)
        {
            mCachedStack = key;
            mCachedMesh = BuildBlockMesh(BlockRegistry.Get(blockType), metadata);
        }

        var mesh = mCachedMesh!;

        if (mesh.Length == 0)
            return;

        var blockDef = BlockRegistry.Get(blockType);
        var renderType = blockDef.RenderType;
        Matrix4x4 transform;

        if (renderType == RenderingType.Stair)
        {
            transform =
                Matrix4x4.CreateTranslation(-0.5f, -0.5f, -0.5f)
                * Matrix4x4.CreateRotationX(float.DegreesToRadians(180f))
                * Matrix4x4.CreateRotationY(float.DegreesToRadians(135f))
                * Matrix4x4.CreateRotationX(float.DegreesToRadians(-30f))
                * Matrix4x4.CreateScale(BLOCK_SCALE)
                * a.SwingTurn
                * Matrix4x4.CreateTranslation(0.52f + a.BobX + a.SwingX, -0.38f + a.SwingY - a.BobY, -0.75f + a.SwingZ)
                * Matrix4x4.CreateRotationZ(float.DegreesToRadians(a.BobTilt));
        }
        else if (UsesThickSpriteInHand(blockDef) || blockDef.UsesItemAtlas)
        {
            transform =
                Matrix4x4.CreateTranslation(-0.5f, -0.5f, 0f)
                * Matrix4x4.CreateScale(ITEM_SCALE)
                * Matrix4x4.CreateRotationZ(float.DegreesToRadians(mDecoRotZ))
                * Matrix4x4.CreateRotationX(float.DegreesToRadians(mDecoRotX))
                * Matrix4x4.CreateRotationY(float.DegreesToRadians(mDecoRotY))
                * a.SwingTurn
                * Matrix4x4.CreateTranslation(mDecoTransX + a.BobX + a.SwingX, mDecoTransY + a.SwingY - a.BobY,
                    mDecoTransZ + a.SwingZ)
                * Matrix4x4.CreateRotationZ(float.DegreesToRadians(a.BobTilt));
        }
        else
        {
            transform =
                Matrix4x4.CreateTranslation(-0.5f, -0.5f, -0.5f)
                * Matrix4x4.CreateRotationZ(float.DegreesToRadians(mBlockRotZ))
                * Matrix4x4.CreateRotationY(float.DegreesToRadians(mBlockRotY))
                * Matrix4x4.CreateRotationX(float.DegreesToRadians(mBlockRotX))
                * Matrix4x4.CreateScale(BLOCK_SCALE)
                * a.SwingTurn
                * Matrix4x4.CreateTranslation(mBlockTransX + a.BobX + a.SwingX, mBlockTransY + a.SwingY - a.BobY,
                    mBlockTransZ + a.SwingZ)
                * Matrix4x4.CreateRotationZ(float.DegreesToRadians(a.BobTilt));
        }

        Vector3 tint = HeldBlockShape.Tint(blockType, metadata);

        SetItemShader(transform * proj, HeldLight(skyLight, blockLight), tint);
        GlContext.Gl.Disable(EnableCap.CullFace);
        (blockDef.UsesItemAtlas ? mItemTexture : mWorldTexture).Use(TextureUnit.Texture0);
        UploadAndDraw(mesh);
        GlContext.Gl.Enable(EnableCap.CullFace);
    }

    private void RenderHeldItem(ItemStack stack, Matrix4x4 proj, FrameAnim a,
        float skyLight, float blockLight, float cameraPitch)
    {
        if (stack.Item == ItemType.Map)
        {
            RenderHeldMap(stack, proj, a, skyLight, blockLight, cameraPitch);
            return;
        }

        // The coords are part of the key: a fishing rod swaps its icon while the line is out without the stack changing
        var itemCoords = ItemRegistry.Get(stack.Item).ItemCoords;
        if (mCachedStack != stack || !mCachedItemCoords.Equals(itemCoords))
        {
            mCachedStack = stack;
            mCachedItemCoords = itemCoords;
            mCachedMesh = BuildThickSpriteMesh(itemCoords, mItemAtlasAlpha,
                mItemAtlasTilePixels);
        }

        var mesh = mCachedMesh!;

        if (mesh.Length == 0)
            return;

        bool isTool = ItemRegistry.Get(stack.Item).IsTool;
        bool isBow = stack.Item == ItemType.Bow;
        float rz = isTool ? mItemRotZ : mDecoRotZ;
        float rx = isTool ? mItemRotX : mDecoRotX;
        float ry = isTool ? mItemRotY : mDecoRotY;
        float tx = isBow ? mDecoTransX : isTool ? mItemTransX : mDecoTransX;
        float ty = isBow ? mDecoTransY : isTool ? mItemTransY : mDecoTransY;
        float tz = isBow ? mDecoTransZ : isTool ? mItemTransZ : mDecoTransZ;

        Matrix4x4 transform =
            Matrix4x4.CreateTranslation(-0.5f, -0.5f, 0f)
            * Matrix4x4.CreateScale(ITEM_SCALE)
            * Matrix4x4.CreateRotationZ(float.DegreesToRadians(rz))
            * Matrix4x4.CreateRotationX(float.DegreesToRadians(rx))
            * Matrix4x4.CreateRotationY(float.DegreesToRadians(ry))
            * a.SwingTurn
            * Matrix4x4.CreateTranslation(tx + a.BobX + a.SwingX, ty + a.SwingY - a.BobY, tz + a.SwingZ)
            * Matrix4x4.CreateRotationZ(float.DegreesToRadians(a.BobTilt));

        SetItemShader(transform * proj, HeldLight(skyLight, blockLight), stack.IconTint);
        GlContext.Gl.Disable(EnableCap.CullFace);
        mItemTexture.Use(TextureUnit.Texture0);
        UploadAndDraw(mesh);
        GlContext.Gl.Enable(EnableCap.CullFace);
    }

    private float[]? mMapMesh;
    private float[]? mMarkerMesh;

    /// <summary>Two flat quads: the border, scaled up slightly so it peeks out, then the live terrain on top</summary>
    private void RenderHeldMap(ItemStack stack, Matrix4x4 proj, FrameAnim a, float skyLight, float blockLight, float cameraPitch)
    {
        mMapMesh ??= BuildFlatSpriteMesh(new TextureCoords() { TopLeft = Vector2.Zero, BottomRight = Vector2.One });

        const float MAP_SCALE = 0.9f;
        const float BORDER_SCALE = 1.12f;

        float vanillaPitch = -cameraPitch;
        float f8 = Math.Clamp(1f - vanillaPitch / 45f + 0.1f, 0f, 1f);
        f8 = -MathF.Cos(f8 * MathF.PI) * 0.5f + 0.5f;
        float mapTiltX = f8 * -85f;

        Matrix4x4 BuildTransform(float scale) =>
            Matrix4x4.CreateTranslation(-0.5f, -0.5f, 0f)
            * Matrix4x4.CreateScale(scale)
            * Matrix4x4.CreateRotationX(float.DegreesToRadians(mapTiltX))
            * Matrix4x4.CreateTranslation(0f + a.BobX, -0.35f + a.SwingY - a.BobY, -1.15f + a.SwingZ)
            * Matrix4x4.CreateRotationZ(float.DegreesToRadians(a.BobTilt));

        float light = HeldLight(skyLight, blockLight);
        var item = (ItemMap)ItemRegistry.Get(stack.Item);

        GlContext.Gl.Disable(EnableCap.CullFace);
        GlContext.Gl.Disable(EnableCap.DepthTest);

        if (item.GetBackground() is TextureHandle bgTh)
        {
            SetItemShader(BuildTransform(MAP_SCALE * BORDER_SCALE) * proj, light);
            bgTh.Texture.Use(TextureUnit.Texture0);
            UploadAndDraw(mMapMesh);
        }

        if (item.GetTexture(stack) is TextureHandle terrainTh)
        {
            SetItemShader(BuildTransform(MAP_SCALE) * proj, light);
            terrainTh.Texture.Use(TextureUnit.Texture0);
            UploadAndDraw(mMapMesh);
            
            const float MARKER_SIZE = 8f / MapData.SIZE;
            int tick = (int)(Environment.TickCount64 / 50);
            if (stack.ExtraData != 0 && item.GetIcons() is TextureHandle iconTh &&
                ItemMap.PlayerMarker(MapRegistry.Get(stack.ExtraData), ItemMap.DimensionOf(mWorld), mCamera.Position,
                    mCamera.Front, tick) is { } marker)
            {
                mMarkerMesh ??= BuildFlatSpriteMesh(new TextureCoords()
                    { TopLeft = new Vector2(0f, 0.75f), BottomRight = new Vector2(0.25f, 1f) });

                var place = Matrix4x4.CreateTranslation(-0.5f, -0.5f, 0f) * Matrix4x4.CreateScale(MARKER_SIZE) *
                            Matrix4x4.CreateRotationZ(marker.Angle) * Matrix4x4.CreateTranslation(marker.U, marker.V, 0f);
                SetItemShader(place * BuildTransform(MAP_SCALE) * proj, light);
                iconTh.Texture.Use(TextureUnit.Texture0);
                UploadAndDraw(mMarkerMesh);
            }

        }

        GlContext.Gl.Enable(EnableCap.DepthTest);
        GlContext.Gl.Enable(EnableCap.CullFace);
    }

    private static float HeldLight(float skyLight, float blockLight) =>
        Math.Max(MathF.Max(skyLight - (1f - Entity.SunlightLevel), 0f), blockLight);

    private void SetItemShader(Matrix4x4 mvp, float lightLevel, Vector3? tint = null)
    {
        mShader.Use();
        mShader.SetInt("tex", 0);
        mShader.SetFloat("lightLevel", lightLevel);
        mShader.SetVector3("uTint", tint ?? Vector3.One);
        mShader.SetMatrix4("mvp", mvp);
    }

    private void UploadAndDraw(float[] mesh)
    {
        var gl = GlContext.Gl;
        gl.BindVertexArray(mVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, mVbo);
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, mesh, BufferUsageARB.DynamicDraw);
        gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)(mesh.Length / 6));
        gl.BindVertexArray(0);
    }

    private float[] BuildBlockMesh(Block block, byte metadata)
    {
        if (block.UsesItemAtlas)
            return BuildThickSpriteMesh(block.ItemIconTextureCoords, mItemAtlasAlpha, mItemAtlasTilePixels);

        var min = block.BoundsMin;
        var max = block.BoundsMax;
        var verts = new List<float>();

        if (block.Type == BlockType.Cactus)
        {
            foreach (var (faces, fMin, fMax) in HeldBlockShape.CactusFaces)
                AddBox(verts, fMin, fMax, block.TopTextureCoords, block.BottomTextureCoords, block.FrontTextureCoords,
                    block.BackTextureCoords, block.RightTextureCoords, block.LeftTextureCoords, faces);
            return verts.ToArray();
        }

        if (HeldBlockShape.IsBoxShaped(block))
        {
            var f = HeldBlockShape.FaceTextures(block, metadata);
            AddBox(verts, min, max, f.Top, f.Bottom, f.Front, f.Back, f.Right, f.Left);

            return verts.ToArray();
        }

        if (block.RenderType == RenderingType.Stair)
        {
            Vector3 mid = new(max.X, min.Y + 0.5f * (max.Y - min.Y), max.Z);
            AddBox(verts, min, mid, block.TopTextureCoords, block.BottomTextureCoords, block.FrontTextureCoords,
                block.BackTextureCoords, block.RightTextureCoords, block.LeftTextureCoords);

            AddBox(verts, new Vector3(min.X, mid.Y, min.Z + 0.5f * (max.Z - min.Z)), max, block.TopTextureCoords,
                block.BottomTextureCoords, block.FrontTextureCoords, block.BackTextureCoords, block.RightTextureCoords,
                block.LeftTextureCoords);

            for (int i = 0; i < verts.Count; i += 6)
            {
                verts[i + 1] = 1f - verts[i + 1];
                verts[i + 2] = 1f - verts[i + 2];
            }

            return verts.ToArray();
        }

        if (block.Type == BlockType.Fence)
        {
            AddFenceBoxes(verts);
            return verts.ToArray();
        }

        if (UsesThickSpriteInHand(block))
            return BuildThickSpriteMesh(block.GetIconTexture(metadata), mWorldAtlasAlpha, mWorldAtlasTilePixels);

        return BuildFlatSpriteMesh(block.GetIconTexture(metadata));
    }

    /// <summary>Shared by the mesh choice and the hand transform, so both always agree on which blocks are thick sprites</summary>
    private static bool UsesThickSpriteInHand(Block block) =>
        block.RenderType == RenderingType.Cross || block.RenderType == RenderingType.Torch
        || block.Type is BlockType.Lever or BlockType.Ladder or BlockType.Trapdoor
            or BlockType.Rail or BlockType.PoweredRail or BlockType.DetectorRail;

    private float[] BuildThickSpriteMesh(TextureCoords tileTex, byte[,] atlasAlpha, int tilePixels)
    {
        var verts = new List<float>();
        int tp = tilePixels;
        float ps = 1.0f / tp;
        float hd = THICK_DEPTH * 0.5f;
        float tps = (tileTex.BottomRight.X - tileTex.TopLeft.X) / tp;

        float uBase = tileTex.TopLeft.X;
        float vBase = tileTex.TopLeft.Y;

        for (int py = 0; py < tp; py++)
        {
            for (int px = 0; px < tp; px++)
            {
                int atlasCol = (int)(uBase / (1.0f / UvHelper.TILE_COUNT) * tp) + px;
                int atlasRow = (int)(vBase / (1.0f / UvHelper.TILE_COUNT) * tp) + py;

                if (atlasAlpha[atlasCol, atlasRow] < 10)
                    continue;

                float x0 = px * ps;
                float x1 = (px + 1) * ps;
                float y0 = py * ps;
                float y1 = (py + 1) * ps;
                float z0 = -hd;
                float z1 = hd;

                float uMid = uBase + (px + 0.5f) * tps;
                float vMid = vBase + (py + 0.5f) * tps;

                bool hasLeft = px > 0 && atlasAlpha[atlasCol - 1, atlasRow] >= 10;
                bool hasRight = px < tp - 1 && atlasAlpha[atlasCol + 1, atlasRow] >= 10;
                bool hasTop = py < tp - 1 && atlasAlpha[atlasCol, atlasRow + 1] >= 10;
                bool hasBottom = py > 0 && atlasAlpha[atlasCol, atlasRow - 1] >= 10;

                AddThickQuad(verts, new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1),
                    new Vector3(x0, y1, z1), uMid, vMid, SHADE_FRONT);
                AddThickQuad(verts, new Vector3(x1, y0, z0), new Vector3(x0, y0, z0), new Vector3(x0, y1, z0),
                    new Vector3(x1, y1, z0), uMid, vMid, SHADE_BACK);

                if (!hasLeft)
                {
                    AddThickQuad(verts, new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, z1),
                        new Vector3(x0, y1, z0), uMid, vMid, SHADE_LEFT);
                }
                if (!hasRight)
                {
                    AddThickQuad(verts, new Vector3(x1, y0, z1), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0),
                        new Vector3(x1, y1, z1), uMid, vMid, SHADE_RIGHT);
                }
                if (!hasBottom)
                {
                    AddThickQuad(verts, new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y0, z0),
                        new Vector3(x0, y0, z0), uMid, vMid, SHADE_BOTTOM);
                }
                if (!hasTop)
                {
                    AddThickQuad(verts, new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1),
                        new Vector3(x0, y1, z1), uMid, vMid, SHADE_TOP);
                }
            }
        }

        return verts.ToArray();
    }

    private static float[] BuildFlatSpriteMesh(TextureCoords tex)
    {
        var verts = new List<float>();
        float u0 = tex.TopLeft.X, v0 = tex.TopLeft.Y;
        float u1 = tex.BottomRight.X, v1 = tex.BottomRight.Y;

        AddVertex(verts, new Vector3(0, 0, 0), u0, v0, 1f);
        AddVertex(verts, new Vector3(1, 0, 0), u1, v0, 1f);
        AddVertex(verts, new Vector3(1, 1, 0), u1, v1, 1f);
        AddVertex(verts, new Vector3(0, 0, 0), u0, v0, 1f);
        AddVertex(verts, new Vector3(1, 1, 0), u1, v1, 1f);
        AddVertex(verts, new Vector3(0, 1, 0), u0, v1, 1f);

        return verts.ToArray();
    }

    private static void AddFenceBoxes(List<float> verts)
    {
        var postTex = UvHelper.FromPartialTile(4, 2, 0, 0, 4, 4);
        var railTex = UvHelper.FromPartialTile(4, 2, 0, 4, 6, 2);

        const float PX0 = 6f / 16f, PX1 = 10f / 16f, RAIL_H = 2f / 16f;

        AddBox(verts, new Vector3(PX0, 0f, PX0), new Vector3(PX1, 1f, PX1),
            postTex, postTex, postTex, postTex, postTex, postTex);

        AddBox(verts, new Vector3(PX1, 6f / 16f, PX0), new Vector3(1f, 6f / 16f + RAIL_H, PX1),
            railTex, railTex, railTex, railTex, railTex, railTex);
        AddBox(verts, new Vector3(PX1, 12f / 16f, PX0), new Vector3(1f, 12f / 16f + RAIL_H, PX1),
            railTex, railTex, railTex, railTex, railTex, railTex);

        AddBox(verts, new Vector3(PX0, 6f / 16f, PX1), new Vector3(PX1, 6f / 16f + RAIL_H, 1f),
            railTex, railTex, railTex, railTex, railTex, railTex);
        AddBox(verts, new Vector3(PX0, 12f / 16f, PX1), new Vector3(PX1, 12f / 16f + RAIL_H, 1f),
            railTex, railTex, railTex, railTex, railTex, railTex);
    }

    private static void AddBox(List<float> verts, Vector3 min, Vector3 max, TextureCoords top, TextureCoords bottom,
        TextureCoords front, TextureCoords back, TextureCoords right, TextureCoords left, int faces = HeldBlockShape.ALL)
    {
        if ((faces & HeldBlockShape.TOP) != 0)
        {
            AddQuad(verts,
                new Vector3(min.X, max.Y, min.Z), new Vector3(max.X, max.Y, min.Z),
                new Vector3(max.X, max.Y, max.Z), new Vector3(min.X, max.Y, max.Z),
                top, SHADE_TOP);
        }

        if ((faces & HeldBlockShape.BOTTOM) != 0)
        {
            AddQuad(verts,
                new Vector3(min.X, min.Y, max.Z), new Vector3(max.X, min.Y, max.Z),
                new Vector3(max.X, min.Y, min.Z), new Vector3(min.X, min.Y, min.Z),
                bottom, SHADE_BOTTOM);
        }

        if ((faces & HeldBlockShape.FRONT) != 0)
        {
            AddQuad(verts,
                new Vector3(min.X, min.Y, max.Z), new Vector3(min.X, max.Y, max.Z),
                new Vector3(max.X, max.Y, max.Z), new Vector3(max.X, min.Y, max.Z),
                front, SHADE_FRONT);
        }

        if ((faces & HeldBlockShape.BACK) != 0)
        {
            AddQuad(verts,
                new Vector3(max.X, min.Y, min.Z), new Vector3(max.X, max.Y, min.Z),
                new Vector3(min.X, max.Y, min.Z), new Vector3(min.X, min.Y, min.Z),
                back, SHADE_BACK);
        }

        if ((faces & HeldBlockShape.RIGHT) != 0)
        {
            AddQuad(verts,
                new Vector3(max.X, min.Y, max.Z), new Vector3(max.X, max.Y, max.Z),
                new Vector3(max.X, max.Y, min.Z), new Vector3(max.X, min.Y, min.Z),
                right, SHADE_RIGHT);
        }

        if ((faces & HeldBlockShape.LEFT) != 0)
        {
            AddQuad(verts,
                new Vector3(min.X, min.Y, min.Z), new Vector3(min.X, max.Y, min.Z),
                new Vector3(min.X, max.Y, max.Z), new Vector3(min.X, min.Y, max.Z),
                left, SHADE_LEFT);
        }
    }

    private static void AddQuad(List<float> verts, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, TextureCoords tex,
        float shade)
    {
        float u0 = tex.TopLeft.X, v0t = tex.TopLeft.Y;
        float u1 = tex.BottomRight.X, v1t = tex.BottomRight.Y;

        AddVertex(verts, v0, u0, v0t, shade);
        AddVertex(verts, v1, u0, v1t, shade);
        AddVertex(verts, v2, u1, v1t, shade);
        AddVertex(verts, v0, u0, v0t, shade);
        AddVertex(verts, v2, u1, v1t, shade);
        AddVertex(verts, v3, u1, v0t, shade);
    }

    private static void AddThickQuad(List<float> verts, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, float uMid,
        float vMid, float shade)
    {
        AddVertex(verts, v0, uMid, vMid, shade);
        AddVertex(verts, v1, uMid, vMid, shade);
        AddVertex(verts, v2, uMid, vMid, shade);
        AddVertex(verts, v0, uMid, vMid, shade);
        AddVertex(verts, v2, uMid, vMid, shade);
        AddVertex(verts, v3, uMid, vMid, shade);
    }

    private static void AddVertex(List<float> verts, Vector3 pos, float u, float v, float shade)
    {
        verts.Add(pos.X);
        verts.Add(pos.Y);
        verts.Add(pos.Z);
        verts.Add(u);
        verts.Add(v);
        verts.Add(shade);
    }

}
