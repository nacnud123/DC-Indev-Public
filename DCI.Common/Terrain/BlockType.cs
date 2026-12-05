namespace DCI.Terrain;

/// <summary>Identifies every placeable block; values must stay stable across saves (stored as raw bytes).</summary>
public enum BlockType : byte
{
    Air = 0,

    Grass, Dirt, Sand, Gravel, GrassTuft, YellowFlower, RedFlower, BrownMushroom, RedMushroom,
    Sapling, Clay, Sandstone, Stoneslab, DoubleStoneslab, SugarCane, Cactus, DeadBush,

    Stone, CobbleStone, MossyCobblestone, Bedrock, SpiderWeb, StoneStair,

    CoalOre, IronOre, GoldOre, DiamondOre, MithrilOre, VoltiteOre,

    Wood, Leaves, Planks, WoodSlab, DoubleWoodSlab, WoodenStair, Sign,

    Glass, Bricks, Glowstone, Sponge, Obsidian, Bookcase, DiamondBlock, GoldBlock, IronBlock, MithrilBlock, TNT,
    WorkBench, Furnace, FurnaceLit, Chest, DoubleChest, Bed,

    Wool,

    Torch,

    Water, Lava,

    Fire, DuncanBlock,

    Farmland, WheatStage0, WheatStage1, WheatStage2, WheatStage3, WheatStage4,

    VoltiteWire, Lever, WoodDoor, StoneButton, VoltiteTorchLit, VoltiteTorchOff, VoltiteRepeaterOn, VoltiteRepeaterOff, Trapdoor, Ladder, Fence, Rail, PoweredRail,
    
    SnowLayer, Ice,
    
    WallSign,
    
    Emberstone, MireSand, NetherPortal,
    
    SnowBlock, Pumpkin, JackOLantern,
    CobbleStair, SandstoneSlab, DoubleSandstoneSlab, CobbleSlab, DoubleCobbleSlab, Cake, IronDoor,
    StonePlate, WoodPlate, DetectorRail,
    NoteBlock, Jukebox, Dispenser,
    Piston, StickyPiston, PistonHead,
    MobSpawner, DoubleStoneSlab,
    VoltiteOreLit,
    
    HugeBrownMushroom,
    HugeRedMushroom,
    
    All = 255
}

/// <summary>Which mesh shape ChunkMeshBuilder builds for a block</summary>
public enum RenderingType : byte
{
    Normal,
    Cross,
    Torch,
    Slab,
    Stair,
    Fire,
    Flat
}

public enum MeshShape : byte
{
    None,
    Cube,
    Cross,
    Torch,
    Slab,
    Stair,
    Fire,
    Fluid,
    Ice,
    Facing,
    DoubleChest,
    Farmland,
    Door,
    Repeater,
    SixWay,
    Piston,
    PistonHead,
    Cactus,
    Portal,
    Wire,
    Lever,
    Button,
    Cake,
    Fence,
    Rail,
    Ladder,
    Trapdoor,
    Bed,
    Plate
}

/// <summary>A block's break sound, particles and tool group</summary>
public enum BlockBreakMaterial : byte
{
    None,
    Dirt,
    Grass,
    Stone,
    Glass,
    Wool,
    Sand,
    Gravel,
    Wooden,
    Water,
    Lava,
    Fire
}
