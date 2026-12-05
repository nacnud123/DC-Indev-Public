using System;
using System.Collections.Generic;
using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain.Blocks.Food;
using DCI.Terrain.Blocks.Interaction;
using DCI.Terrain.Blocks.Voltite;
using DCI.Utils;

namespace DCI.Terrain.Blocks;

/// <summary>One shared Block instance per BlockType, keyed by the byte stored in each Chunk's block array</summary>
public static class BlockRegistry
{
    private static readonly Dictionary<BlockType, Block> Blocks = new();

    private static readonly Block?[] sByType = new Block?[256];

    static BlockRegistry()
    {
        Register(new SimpleBlock(BlockType.Air, "Air", isSolid: false, showInInventory: false,
            lightOpacity: 0, suffocatesBeneath: true));
        Register(new SimpleBlock(BlockType.DuncanBlock, "Duncan Block", breakMaterial: BlockBreakMaterial.Glass,
            isFlamable: true, top: Uv(13, 4)));

        Register(new BlockGrass());
        Register(new BlockDirt());
        Register(new SimpleBlock(BlockType.Sand, "Sand", top: Uv(11, 0), hardness: 0.5f,
            breakMaterial: BlockBreakMaterial.Sand, preferredTool: ToolType.Shovel, gravityBlock: true));
        Register(new SimpleBlock(BlockType.Gravel, "Gravel", top: Uv(12, 0), hardness: 0.6f,
            breakMaterial: BlockBreakMaterial.Gravel, preferredTool: ToolType.Shovel, gravityBlock: true,
            drop: _ => GameContext.Current.GameRandom.NextSingle() < 0.1f
                ? ItemStack.FromItem(ItemType.Flint)
                : ItemStack.FromBlock(BlockType.Gravel)));
        Register(new SimpleBlock(BlockType.Clay, "Clay", top: Uv(13, 0), hardness: 0.6f,
            breakMaterial: BlockBreakMaterial.Sand, preferredTool: ToolType.Shovel,
            drop: _ => ItemStack.FromItem(ItemType.ClayBall, 4)));

        Register(new SimpleBlock(BlockType.Sandstone, "Sandstone", top: Uv(14, 0), hardness: 0.8f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Wood));
        Register(new BlockIce());
        Register(new BlockSnowLayer());
        var stoneSlabSide = Pv(8, 4, 0, 0, 16, 8);
        Register(new SimpleBlock(BlockType.Stoneslab, "Stone Slab", renderType: RenderingType.Slab, hardness: 2.0f,
            isSolid: true, lightOpacity: 0, breakMaterial: BlockBreakMaterial.Stone,
            preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Wood, boundsMax: new(1, 0.5f, 1),
            top: Uv(8, 4), bottom: Uv(8, 4), side: stoneSlabSide, inventory: stoneSlabSide));
        Register(new SimpleBlock(BlockType.DoubleStoneslab, "Double Stone Slab", top: Uv(8, 4), hardness: 2.0f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe,
            minimumTier: ToolTier.Wood, showInInventory: false));

        var sandSlabSide = Pv(14, 0, 0, 0, 16, 8);
        Register(new SimpleBlock(BlockType.SandstoneSlab, "Sandstone Slab", renderType: RenderingType.Slab,
            hardness: 2.0f,
            isSolid: true, lightOpacity: 0, breakMaterial: BlockBreakMaterial.Stone,
            preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Wood, boundsMax: new(1, 0.5f, 1),
            top: Uv(14, 0), bottom: Uv(14, 0), side: sandSlabSide, inventory: sandSlabSide));
        Register(new SimpleBlock(BlockType.DoubleSandstoneSlab, "Double Sandstone Slab", top: Uv(14, 0), hardness: 2.0f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe,
            minimumTier: ToolTier.Wood, showInInventory: false));

        var cobbleSlabSide = Pv(1, 0, 0, 0, 16, 8);
        Register(new SimpleBlock(BlockType.CobbleSlab, "Cobblestone Slab", renderType: RenderingType.Slab,
            hardness: 2.0f,
            isSolid: true, lightOpacity: 0, breakMaterial: BlockBreakMaterial.Stone,
            preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Wood, boundsMax: new(1, 0.5f, 1),
            top: Uv(1, 0), bottom: Uv(1, 0), side: cobbleSlabSide, inventory: cobbleSlabSide));
        Register(new SimpleBlock(BlockType.DoubleCobbleSlab, "Double Cobblestone Slab", top: Uv(1, 0), hardness: 2.0f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe,
            minimumTier: ToolTier.Wood, showInInventory: false));

        Register(new SimpleBlock(BlockType.Stone, "Stone", top: Uv(0, 0), hardness: 1.5f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe,
            minimumTier: ToolTier.Wood, drop: _ => ItemStack.FromBlock(BlockType.CobbleStone)));
        Register(new SimpleBlock(BlockType.CobbleStone, "Cobblestone", top: Uv(1, 0), hardness: 2.0f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Wood));
        Register(new SimpleBlock(BlockType.MossyCobblestone, "Mossy Cobblestone", top: Uv(2, 0), hardness: 2.0f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Wood));

        Register(new SimpleBlock(BlockType.Bedrock, "Bedrock", top: Uv(3, 0), hardness: -1f,
            breakMaterial: BlockBreakMaterial.Stone, isBreakable: false, showInInventory: false));
        Register(new SimpleBlock(BlockType.StoneStair, "Stone Stair", renderType: RenderingType.Stair,
            isSolid: true, lightOpacity: 0, top: Uv(0, 0), hardness: 1.5f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Wood));
        Register(new SimpleBlock(BlockType.CobbleStair, "Cobblestone Stair", renderType: RenderingType.Stair,
            isSolid: true, lightOpacity: 0, top: Uv(1, 0), hardness: 2.0f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Wood));

        Register(new SimpleBlock(BlockType.CoalOre, "Coal Ore", top: Uv(0, 1), hardness: 3.0f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe,
            minimumTier: ToolTier.Wood, drop: _ => ItemStack.FromItem(ItemType.Coal)));

        Register(new SimpleBlock(BlockType.IronOre, "Iron Ore", top: Uv(1, 1), hardness: 3.0f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Stone));

        Register(new SimpleBlock(BlockType.GoldOre, "Gold Ore", top: Uv(2, 1), hardness: 3.0f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Iron));

        Register(new SimpleBlock(BlockType.MithrilOre, "Mithril Ore", top: Uv(4, 1), hardness: 3.0f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Stone,
            drop: _ => ItemStack.FromItem(ItemType.Mithril, GameContext.Current.GameRandom.Next(4, 9))));

        Register(new BlockVoltiteOre(lit: false));
        Register(new BlockVoltiteOre(lit: true));

        Register(new SimpleBlock(BlockType.DiamondOre, "Diamond Ore", top: Uv(3, 1), hardness: 3.0f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe,
            minimumTier: ToolTier.Iron, drop: _ => ItemStack.FromItem(ItemType.Diamond)));

        Register(new BlockWood());
        Register(new BlockLeaves());
        Register(new SimpleBlock(BlockType.Planks, "Planks", top: Uv(4, 2), hardness: 2.0f,
            breakMaterial: BlockBreakMaterial.Wooden, preferredTool: ToolType.Axe, isFlamable: true));
        var woodSlabSide = Pv(4, 2, 0, 0, 16, 8);
        Register(new SimpleBlock(BlockType.WoodSlab, "Wood Slab", renderType: RenderingType.Slab, hardness: 2.0f,
            isSolid: true, lightOpacity: 0, breakMaterial: BlockBreakMaterial.Wooden,
            preferredTool: ToolType.Axe, isFlamable: true, boundsMax: new(1, 0.5f, 1),
            top: Uv(4, 2), bottom: Uv(4, 2), side: woodSlabSide, inventory: woodSlabSide));
        Register(new SimpleBlock(BlockType.DoubleWoodSlab, "Double Wood Slab", top: Uv(4, 2), hardness: 2.0f,
            breakMaterial: BlockBreakMaterial.Wooden, preferredTool: ToolType.Axe,
            isFlamable: true, showInInventory: false));
        Register(new SimpleBlock(BlockType.WoodenStair, "Wood Stair", renderType: RenderingType.Stair, hardness: 2.0f,
            isSolid: true, lightOpacity: 0, top: Uv(4, 2),
            breakMaterial: BlockBreakMaterial.Wooden, preferredTool: ToolType.Axe, isFlamable: true));

        Register(new SimpleBlock(BlockType.YellowFlower, "Fellow Flower", renderType: RenderingType.Cross,
            isSolid: false, isReplaceable: true, lightOpacity: 0, hardness: 0.0f,
            breakMaterial: BlockBreakMaterial.Grass, isFlamable: true, suffocatesBeneath: true,
            needsSupportBelow: true, top: Uv(14, 2),
            supportedBy: new[] { BlockType.Grass, BlockType.Dirt }));
        Register(new SimpleBlock(BlockType.RedFlower, "Red Flower", renderType: RenderingType.Cross,
            isSolid: false, isReplaceable: true, lightOpacity: 0, hardness: 0.0f,
            breakMaterial: BlockBreakMaterial.Grass, isFlamable: true, suffocatesBeneath: true,
            needsSupportBelow: true, top: Uv(15, 2),
            supportedBy: new[] { BlockType.Grass, BlockType.Dirt }));
        Register(new BlockGrassTuft());
        Register(new BlockDeadBush());
        Register(new BlockMushroom(BlockType.BrownMushroom, "Brown Mushroom", 11, 3, BlockBreakMaterial.Grass));
        Register(new BlockMushroom(BlockType.RedMushroom, "Red Mushroom", 12, 3, BlockBreakMaterial.Dirt));
        Register(new SimpleBlock(BlockType.SpiderWeb, "Spiderweb", renderType: RenderingType.Cross,
            isSolid: false, lightOpacity: 0, hardness: 0.2f, breakMaterial: BlockBreakMaterial.Wool,
            slowsEntities: true, top: Uv(13, 3), drop: _ => ItemStack.FromItem(ItemType.String)));
        Register(new BlockSapling());

        Register(new SimpleBlock(BlockType.Glass, "Glass", top: Uv(1, 4), hardness: 0.3f,
            breakMaterial: BlockBreakMaterial.Glass, lightOpacity: 2, drop: _ => null));
        Register(new SimpleBlock(BlockType.Bricks, "Bricks", top: Uv(0, 4), hardness: 2.0f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Wood));
        Register(new BlockSponge());
        Register(new SimpleBlock(BlockType.Glowstone, "Lumenstone", top: Uv(4, 4), hardness: 0.3f,
            breakMaterial: BlockBreakMaterial.Glass, preferredTool: ToolType.Pickaxe, lightEmission: 15,
            drop: _ => ItemStack.FromItem(ItemType.GlowstoneDust, GameContext.Current.GameRandom.Next(2, 5)),
            lightColor: new Vector3(1.0f, 0.85f, 0.6f)));
        Register(new SimpleBlock(BlockType.Obsidian, "Obsidian", top: Uv(15, 0), hardness: 10f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Diamond));
        Register(new SimpleBlock(BlockType.Bookcase, "Bookcase", top: Uv(4, 2), bottom: Uv(4, 2), side: Uv(5, 4),
            hardness: 1.5f,
            breakMaterial: BlockBreakMaterial.Wooden, preferredTool: ToolType.Axe, isFlamable: true));
        Register(new SimpleBlock(BlockType.DiamondBlock, "Diamond Block", top: Uv(10, 1), hardness: 5f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Iron));
        Register(new SimpleBlock(BlockType.GoldBlock, "Gold Block", top: Uv(9, 1), hardness: 3f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Iron));
        Register(new SimpleBlock(BlockType.IronBlock, "Iron Block", top: Uv(8, 1), hardness: 5f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Stone));
        Register(new SimpleBlock(BlockType.MithrilBlock, "Mithril Block", top: Uv(11, 1), hardness: 3f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Stone));


        Register(new BlockTNT());
        Register(new BlockWorkbench());
        Register(new SimpleBlock(BlockType.Furnace, "Furnace", top: Uv(7, 8), bottom: Uv(7, 8), front: Uv(4, 5), side: Uv(6, 5), hardness: 3.5f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Wood,
            meshShape: MeshShape.Facing));
        // Same top, bottom and sides as the unlit furnace; only the front changes when it burns
        Register(new SimpleBlock(BlockType.FurnaceLit, "Furnace", top: Uv(7, 8), bottom: Uv(7, 8), front: Uv(5, 5), side: Uv(6, 5),
            hardness: 3.5f, breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe,
            minimumTier: ToolTier.Wood, lightEmission: 13, showInInventory: false,
            drop: _ => ItemStack.FromBlock(BlockType.Furnace), meshShape: MeshShape.Facing));
        Register(new SimpleBlock(BlockType.Chest, "Chest", top: Uv(0, 6), bottom: Uv(0, 6), side: Uv(1, 6),
            front: Uv(2, 6),
            hardness: 2.5f, breakMaterial: BlockBreakMaterial.Wooden, preferredTool: ToolType.Axe, isFlamable: true,
            meshShape: MeshShape.Facing));
        Register(new SimpleBlock(BlockType.DoubleChest, "Chest", top: Uv(0, 6), bottom: Uv(0, 6), side: Uv(1, 6),
            front: Uv(2, 6),
            hardness: 2.5f, breakMaterial: BlockBreakMaterial.Wooden, preferredTool: ToolType.Axe,
            isFlamable: true, showInInventory: false, drop: _ => ItemStack.FromBlock(BlockType.Chest),
            meshShape: MeshShape.DoubleChest));

        Register(new SimpleBlock(BlockType.Wool, "Wool", top: Uv(2, 4), hardness: 0.8f,
            breakMaterial: BlockBreakMaterial.Wool, isFlamable: true,
            drop: meta => ItemStack.FromBlock(BlockType.Wool, 1, meta),
            nameFor: meta => $"{SpacedName(((GameEntity.Sheep.WoolColor)(meta & 15)).ToString())} Wool"));

        Register(new BlockTorch());

        Register(new BlockWater());
        Register(new BlockLava());

        Register(new SimpleBlock(BlockType.Emberstone, "Emberstone", top: Uv(9, 4), hardness: 0.4f,
            breakMaterial: BlockBreakMaterial.Stone, preferredTool: ToolType.Pickaxe, minimumTier: ToolTier.Wood,
            isFlamable: true,
            drop: _ => ItemStack.FromBlock(BlockType.Emberstone)));
        Register(new BlockMireSand());
        Register(new BlockNetherPortal());

        Register(new BlockFire());

        Register(new BlockFarmland());
        Register(new BlockWheatStage0());
        Register(new BlockWheatStage1());
        Register(new BlockWheatStage2());
        Register(new BlockWheatStage3());
        Register(new BlockWheatStage4());

        Register(new BlockVoltiteWire());
        Register(new BlockLever());
        Register(new BlockDoor());
        Register(new BlockDoor(BlockType.IronDoor, "Iron Door", handOpenable: false));
        Register(new BlockButton());
        Register(new BlockVoltiteTorchLit());
        Register(new BlockVoltiteTorchOff());
        Register(new BlockVoltiteRepeaterOn());
        Register(new BlockVoltiteRepeaterOff());

        Register(new BlockTrapdoor());
        Register(new BlockLadder());
        Register(new SimpleBlock(BlockType.Fence, "Fence", renderType: RenderingType.Flat,
            isSolid: true, lightOpacity: 0, bottom: Uv(0, 0), side: Uv(4, 2), boundsMax: new(1f, 1.5f, 1f),
            hardness: 2.0f,
            breakMaterial: BlockBreakMaterial.Wooden, preferredTool: ToolType.Axe, isFlamable: true,
            drop: _ => ItemStack.FromBlock(BlockType.Fence), meshShape: MeshShape.Fence));
        Register(new BlockSign());
        Register(new BlockWallSign());
        Register(new BlockBed());
        Register(new BlockRail());
        Register(new BlockPoweredRail());
        Register(new BlockDetectorRail());

        Register(new BlockSugarCane());
        Register(new BlockCactus());

        Register(new SimpleBlock(BlockType.SnowBlock, "Snow", top: Uv(9, 0), hardness: 0.2f,
            breakMaterial: BlockBreakMaterial.Sand, preferredTool: ToolType.Shovel,
            toolDrop: (_, tool) =>
                tool?.ToolType == ToolType.Shovel ? ItemStack.FromItem(ItemType.Snowball, 4) : null));

        Register(new SimpleBlock(BlockType.Pumpkin, "Pumpkin", top: Uv(12, 5), bottom: Uv(12, 5), side: Uv(13, 5),
            front: Uv(14, 5), hardness: 1.0f,
            breakMaterial: BlockBreakMaterial.Wooden, preferredTool: ToolType.Axe, meshShape: MeshShape.Facing));
        Register(new SimpleBlock(BlockType.JackOLantern, "Jack O'Lantern", top: Uv(12, 5), bottom: Uv(12, 5),
            side: Uv(13, 5), front: Uv(15, 5), hardness: 1.0f,
            breakMaterial: BlockBreakMaterial.Wooden, preferredTool: ToolType.Axe, lightEmission: 15,
            meshShape: MeshShape.Facing));

        Register(new BlockCake());

        Register(new BlockDispenser());

        Register(new BlockNoteBlock());
        Register(new BlockJukebox());

        Register(new BlockPiston(BlockType.Piston, "Piston", sticky: false));
        Register(new BlockPiston(BlockType.StickyPiston, "Sticky Piston", sticky: true));
        Register(new BlockPistonHead());

        Register(
            new BlockPressurePlate(BlockType.StonePlate, "Stone Pressure Plate", BlockType.Stone, anyEntity: false));
        Register(
            new BlockPressurePlate(BlockType.WoodPlate, "Wooden Pressure Plate", BlockType.Planks, anyEntity: true));

        Register(new BlockMobSpawner());

        Register(new BlockHugeMushroom(red: false));
        Register(new BlockHugeMushroom(red: true));
    }

    private static TextureCoords Uv(int col, int row) => UvHelper.FromTileCoords(col, row);

    private static TextureCoords Pv(int col, int row, float sx, float sy, int w, int h)
        => UvHelper.FromPartialTile(col, row, sx, sy, w, h);

    public static void Register(Block block)
    {
        Blocks[block.Type] = block;
        sByType[(byte)block.Type] = block;
    }

    public static Block Get(BlockType type) =>
        sByType[(byte)type] ?? throw new ArgumentException($"Unknown block type: {type}");

    public static IEnumerable<Block> GetAll() => Blocks.Values;

    public static bool IsSolid(BlockType type) => Get(type).IsSolid;
    public static bool IsGravityBlock(BlockType type) => Get(type).HasGravity;
    public static bool IsBreakable(BlockType type) => Get(type).IsBreakable;
    public static float GetHardness(BlockType type) => Get(type).Hardness;
    public static bool ShowInInventory(BlockType type) => Get(type).ShowInInventory;
    public static bool BlocksLight(BlockType type) => Get(type).BlocksLight;
    public static int GetBlockOpacity(BlockType type) => Get(type).LightOpacity;
    public static bool GetSuffocatesBeneath(BlockType type) => Get(type).SuffocatesBeneath;
    public static bool IsTransparent(BlockType type) => type == BlockType.Air || Get(type).IsTransparent;
    public static bool GetSlowsEntity(BlockType type) => Get(type).SlowsEntities;

    public static float GetSlipperiness(BlockType type) => Get(type).Slipperiness;
    public static float GetWalkSpeedMultiplier(BlockType type) => Get(type).WalkSpeedMultiplier;
    public static bool IsFlamable(BlockType type) => Get(type).IsFlamable;
    public static string GetName(BlockType type) => Get(type).Name;
    public static string GetName(BlockType type, byte metadata) => Get(type).GetName(metadata);

    public static string SpacedName(string s) =>
        System.Text.RegularExpressions.Regex.Replace(s, "(?<=[a-z])(?=[A-Z])", " ");

    public static TextureCoords GetTopTexture(BlockType type) => Get(type).TopTextureCoords;
    public static TextureCoords GetBottomTexture(BlockType type) => Get(type).BottomTextureCoords;
    public static TextureCoords GetSideTexture(BlockType type) => Get(type).SideTextureCoords;
    public static TextureCoords GetSnowedSideTexture(BlockType type) => Get(type).SnowedSideTextureCoords;
    public static TextureCoords? GetSideOverlayTexture(BlockType type) => Get(type).SideOverlayTextureCoords;

    public static TextureCoords GetFrontTexture(BlockType type) => Get(type).FrontTextureCoords;
    public static TextureCoords GetBackTexture(BlockType type) => Get(type).BackTextureCoords;
    public static TextureCoords GetLeftTexture(BlockType type) => Get(type).LeftTextureCoords;
    public static TextureCoords GetRightTexture(BlockType type) => Get(type).RightTextureCoords;

    public static TextureCoords GetParticleTexture(BlockType type) => Get(type).InventoryTextureCoords;
    public static RenderingType GetRenderType(BlockType type) => Get(type).RenderType;
    public static Vector3 GetBoundsMin(BlockType type) => Get(type).BoundsMin;
    public static Vector3 GetBoundsMax(BlockType type) => Get(type).BoundsMax;
    public static bool NeedsSupportBelow(BlockType type) => Get(type).NeedsSupportBelow;
    public static bool IsFluid(BlockType type) => Get(type).IsFluid;
    public static bool TicksRandomly(BlockType type) => Get(type).TicksRandomly;
    public static bool CanBlockSupport(BlockType type, BlockType beneath) => Get(type).CanBlockSupport(beneath);
    public static BlockBreakMaterial GetBlockBreakMaterial(BlockType type) => Get(type).BreakMaterial;
    public static int GetTickRate(BlockType type) => Get(type).TickRate;
    public static ItemStack? GetDrop(BlockType type, byte metaData = 0) => Get(type).GetDrop(metaData);
    public static ItemStack? GetDrop(BlockType type, byte metaData, Item? tool) => Get(type).GetDrop(metaData, tool);
}