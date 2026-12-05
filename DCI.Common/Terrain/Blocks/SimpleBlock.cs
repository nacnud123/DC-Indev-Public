using System;
using System.Collections.Generic;

using DCI.Items;
using DCI.Rendering;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

/// <summary>A data only block for BlockRegistry's table; states only what differs from Block, missing textures fall back to top</summary>
public class SimpleBlock : Block
{
    private static readonly TextureCoords KDefaultCoords = UvHelper.FromTileCoords(0, 0);

    private readonly BlockType mType;
    private readonly string mName;
    private readonly RenderingType mRenderType;
    private readonly MeshShape? mMeshShape;
    private readonly BlockBreakMaterial mBreakMaterial;
    private readonly float mHardness;
    private readonly bool mIsSolid;
    private readonly bool mIsFlamable;
    private readonly bool mIsReplaceable;
    private readonly bool mHasGravity;
    private readonly bool mIsBreakable;
    private readonly bool mShowInInventory;
    private readonly int mLightEmission;
    private readonly Vector3 mLightColor;
    private readonly int mLightOpacity;
    private readonly ToolType mPreferredTool;
    private readonly ToolTier mMinimumTier;
    private readonly bool mSuffocatesBeneath;
    private readonly bool mNeedsSupportBelow;
    private readonly bool mSlowsEntities;
    private readonly Func<byte, string>? mNameFor;
    private readonly Vector3 mBoundsMax;
    private readonly TextureCoords mTop;
    private readonly TextureCoords mBottom;
    private readonly TextureCoords mSide;
    private readonly TextureCoords mFront;
    private readonly TextureCoords mInventory;
    private readonly Func<byte, ItemStack?>? mDrop;
    private readonly Func<byte, Item?, ItemStack?>? mToolDrop;
    private readonly List<BlockType>? mSupportedBy;

    public SimpleBlock(BlockType type, string name,
        TextureCoords? top = null, TextureCoords? side = null, TextureCoords? bottom = null,
        TextureCoords? front = null, TextureCoords? inventory = null,
        RenderingType renderType = RenderingType.Normal,
        BlockBreakMaterial breakMaterial = BlockBreakMaterial.None,
        float hardness = 1f,
        bool isSolid = true,
        bool isFlamable = false,
        bool isReplaceable = false,
        bool gravityBlock = false,
        bool isBreakable = true,
        bool showInInventory = true,
        int lightEmission = 0,
        int lightOpacity = 15,
        ToolType preferredTool = ToolType.None,
        ToolTier minimumTier = ToolTier.None,
        bool suffocatesBeneath = false,
        bool needsSupportBelow = false,
        bool slowsEntities = false,
        Vector3? boundsMax = null,
        Func<byte, ItemStack?>? drop = null,
        Func<byte, Item?, ItemStack?>? toolDrop = null,
        IReadOnlyList<BlockType>? supportedBy = null,
        Func<byte, string>? nameFor = null,
        Vector3? lightColor = null,
        MeshShape? meshShape = null)
    {
        mType = type;
        mName = name;
        mNameFor = nameFor;
        mRenderType = renderType;
        mMeshShape = meshShape;
        mBreakMaterial = breakMaterial;
        mHardness = hardness;
        mIsSolid = isSolid;
        mIsFlamable = isFlamable;
        mIsReplaceable = isReplaceable;
        mHasGravity = gravityBlock;
        mIsBreakable = isBreakable;
        mShowInInventory = showInInventory;
        mLightEmission = lightEmission;
        mLightColor = lightColor ?? Vector3.One;
        mLightOpacity = lightOpacity;
        mPreferredTool = preferredTool;
        mMinimumTier = minimumTier;
        mSuffocatesBeneath = suffocatesBeneath;
        mNeedsSupportBelow = needsSupportBelow;
        mSlowsEntities = slowsEntities;
        mBoundsMax = boundsMax ?? Vector3.One;
        mTop = top ?? KDefaultCoords;
        mSide = side ?? mTop;
        mBottom = bottom ?? mSide;
        mFront = front ?? mSide;
        mInventory = inventory ?? mTop;
        mDrop = drop;
        mToolDrop = toolDrop;
        mSupportedBy = supportedBy == null ? null : new List<BlockType>(supportedBy);
    }

    public override BlockType Type => mType;
    public override string Name => mName;
    public override string GetName(byte metadata) => mNameFor?.Invoke(metadata) ?? mName;
    public override bool KeepsMetadataAsItem => mNameFor != null;
    public override RenderingType RenderType => mRenderType;
    public override MeshShape MeshShape => mMeshShape ?? base.MeshShape;
    public override BlockBreakMaterial BreakMaterial => mBreakMaterial;
    public override float Hardness => mHardness;
    public override bool IsSolid => mIsSolid;
    public override bool IsFlamable => mIsFlamable;
    public override bool IsReplaceable => mIsReplaceable;
    public override bool HasGravity => mHasGravity;
    public override bool IsBreakable => mIsBreakable;
    public override bool ShowInInventory => mShowInInventory;
    public override int LightEmission => mLightEmission;
    public override Vector3 LightEmissionColor => mLightColor;
    public override int LightOpacity => mLightOpacity;
    public override bool SuffocatesBeneath => mSuffocatesBeneath;
    public override bool NeedsSupportBelow => mNeedsSupportBelow;
    public override bool SlowsEntities => mSlowsEntities;
    public override ToolType PreferredTool => mPreferredTool;
    public override ToolTier MinimumTier => mMinimumTier;
    public override Vector3 BoundsMax => mBoundsMax;
    public override List<BlockType> BlocksThatCanSupport => mSupportedBy ?? base.BlocksThatCanSupport;
    public override ItemStack? GetDrop(byte metadata) => mDrop == null ? base.GetDrop(metadata) : mDrop(metadata);
    public override ItemStack? GetDrop(byte metadata, Item? tool) =>
        mToolDrop != null ? mToolDrop(metadata, tool) : base.GetDrop(metadata, tool);

    public override TextureCoords TopTextureCoords => mTop;
    public override TextureCoords BottomTextureCoords => mBottom;
    public override TextureCoords SideTextureCoords => mSide;
    public override TextureCoords FrontTextureCoords => mFront;
    public override TextureCoords InventoryTextureCoords => mInventory;
}