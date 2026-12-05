using System.Xml.Serialization;

using DCI.Core;
using DCI.Items;
using DCI.Saving;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.BlockEntities;

/// <summary>Chests, double chests, furnaces and signs by world position: furnace ticking and XML save and load.</summary>
public static class BlockEntityManager
{
    private static readonly Dictionary<int, Dictionary<Vector3i, IBlockEntity>> sRegistries = new();
    private static int sDimension;

    private static Dictionary<Vector3i, IBlockEntity> BlockEntities
    {
        get
        {
            if (!sRegistries.TryGetValue(sDimension, out var registry))
                sRegistries[sDimension] = registry = new Dictionary<Vector3i, IBlockEntity>();
            return registry;
        }
    }

    public static int CurrentDimension => sDimension;

    public static void SelectDimension(int dimension) => sDimension = dimension;

    public static ChestData GetOrCreateChest(Vector3i pos)
    {
        if (BlockEntities.TryGetValue(pos, out var e) && e is ChestData c)
            return c;

        var chest = new ChestData(pos);
        BlockEntities[pos] = chest;
        return chest;
    }

    public static DispenserData GetOrCreateDispenser(Vector3i pos)
    {
        if (BlockEntities.TryGetValue(pos, out var e) && e is DispenserData d)
            return d;

        var dispenser = new DispenserData(pos);
        BlockEntities[pos] = dispenser;
        return dispenser;
    }

    public static DispenserData? GetDispenserIfExists(Vector3i pos) =>
        BlockEntities.TryGetValue(pos, out var e) && e is DispenserData d ? d : null;

    public static ChestData? GetChestIfExists(Vector3i pos) =>
        BlockEntities.TryGetValue(pos, out var e) && e is ChestData c ? c : null;

    public static void RegisterChest(Vector3i pos, ChestData chest) => BlockEntities[pos] = chest;

    public static DoubleChestData GetOrCreateDoubleChest(Vector3i pos)
    {
        if (BlockEntities.TryGetValue(pos, out var e) && e is DoubleChestData d)
            return d;

        var dc = new DoubleChestData(pos);
        BlockEntities[pos] = dc;
        return dc;
    }

    public static FurnaceData GetOrCreateFurnace(Vector3i pos)
    {
        if (BlockEntities.TryGetValue(pos, out var e) && e is FurnaceData f)
            return f;

        var furnace = new FurnaceData(pos);
        BlockEntities[pos] = furnace;
        return furnace;
    }

    public static void DestroyAt(Vector3i pos, World world)
    {
        if (BlockEntities.TryGetValue(pos, out var entity))
        {
            entity.DropContents(world);
            BlockEntities.Remove(pos);
        }
    }

    public static void Remove(Vector3i pos) => BlockEntities.Remove(pos);

    public static IEnumerable<FurnaceData> Furnaces => BlockEntities.Values.OfType<FurnaceData>();

    public static void TickFurnaces()
    {
        var world = GameContext.Current.GetWorld;

        foreach (var furnace in BlockEntities.Values.OfType<FurnaceData>())
        {
            TickFurnace(furnace, world);
        }
    }

    private static void TickFurnace(FurnaceData f, World world)
    {
        if (f.BurnTimeRemaining > 0)
            f.BurnTimeRemaining--;

        var recipe = SmeltRegistry.FindMatch(f.InputSlot);
        bool canSmelt = recipe != null && CanOutput(f, recipe.Output);

        // A new fuel item only burns when there's something to smelt
        if (f.BurnTimeRemaining <= 0 && canSmelt && f.FuelSlot.HasValue)
        {
            int fuelTicks = SmeltRegistry.GetFuelValue(f.FuelSlot);
            if (fuelTicks > 0)
            {
                f.BurnTimeRemaining = fuelTicks;
                f.CurrentFuelMax = fuelTicks;
                ConsumeFuelSlot(f);
            }
        }

        if (f.IsLit && canSmelt)
        {
            if (++f.SmeltProgress >= recipe!.TicksToSmelt)
            {
                ProduceOutput(f, recipe);
                f.SmeltProgress = 0;
            }
        }
        else
        {
            f.SmeltProgress = 0;
        }

        // Checked every tick so a furnace saved in the wrong state corrects itself
        if (f.IsLit)
        {
            SwapBlock(world, f.Position, BlockType.Furnace, BlockType.FurnaceLit);
        }
        else
        {
            SwapBlock(world, f.Position, BlockType.FurnaceLit, BlockType.Furnace);
        }
    }

    private static void SwapBlock(World world, Vector3i pos, BlockType from, BlockType to)
    {
        if (world.GetBlock(pos.X, pos.Y, pos.Z) != from)
            return;

        int meta = world.GetMetadata(pos.X, pos.Y, pos.Z);

        world.SetBlock(pos.X, pos.Y, pos.Z, to);

        if (meta != 0)
        {
            world.SetMetadata(pos.X, pos.Y, pos.Z, (byte)meta);
        }

        world.SetChunkAsModified(pos.X, pos.Y, pos.Z);
    }

    private static bool CanOutput(FurnaceData f, ItemStack result)
    {
        if (!f.OutputSlot.HasValue)
            return true;

        if (f.OutputSlot.Value != result)
            return false;

        int max = result.IsBlock
            ? BlockRegistry.Get(result.Block).MaxStackSize
            : ItemRegistry.Get(result.Item).MaxStackSize;

        return f.OutputSlot.Value.Count < max;
    }

    private static void ProduceOutput(FurnaceData f, SmeltRecipe recipe)
    {
        var input = f.InputSlot!.Value;
        f.InputSlot = input.Count <= 1 ? null : input.WithCount(input.Count - 1);

        f.OutputSlot = f.OutputSlot.HasValue
            ? f.OutputSlot.Value.WithCount(f.OutputSlot.Value.Count + recipe.Output.Count)
            : recipe.Output;
    }

    private static void ConsumeFuelSlot(FurnaceData f)
    {
        var fuel = f.FuelSlot!.Value;
        f.FuelSlot = fuel.Count <= 1 ? null : fuel.WithCount(fuel.Count - 1);
    }

    public static void Clear()
    {
        sRegistries.Clear();
        sDimension = 0;
    }

    private static string DimensionPath(string worldSavePath, int dimension)
    {
        if (dimension == 0)
            return worldSavePath;

        string path = Path.Combine(worldSavePath, "Nether");
        Directory.CreateDirectory(path);
        return path;
    }

    public static void SaveAll(string worldSavePath)
    {
        // Reads each registry directly so a save on another thread doesn't change the selected dimension
        foreach (int dimension in new[] { 0, 1 })
        {
            sRegistries.TryGetValue(dimension, out var registry);
            if (dimension == 0 || registry is { Count: > 0 })
            {
                SaveRegistry(registry ?? new Dictionary<Vector3i, IBlockEntity>(), DimensionPath(worldSavePath, dimension));
            }
        }
    }

    public static void LoadAll(string worldSavePath)
    {
        Clear();
        foreach (int dimension in new[] { 0, 1 })
        {
            sDimension = dimension;
            Load(DimensionPath(worldSavePath, dimension));
        }

        sDimension = 0;
    }

    public static void Save(string worldSavePath) => SaveRegistry(BlockEntities, worldSavePath);

    private static void SaveRegistry(Dictionary<Vector3i, IBlockEntity> registry, string worldSavePath)
    {
        var file = new BlockEntityFile();

        foreach (var entity in registry.Values.ToList())
        {
            if (entity is FurnaceData f)
            {
                file.Furnaces.Add(new SerializableFurnace()
                {
                    X = f.Position.X,
                    Y = f.Position.Y,
                    Z = f.Position.Z,
                    Input = f.InputSlot.HasValue ? SerializableStack.From(f.InputSlot.Value) : null,
                    Fuel = f.FuelSlot.HasValue ? SerializableStack.From(f.FuelSlot.Value) : null,
                    Output = f.OutputSlot.HasValue ? SerializableStack.From(f.OutputSlot.Value) : null,
                    BurnTimeRemaining = f.BurnTimeRemaining,
                    SmeltProgress = f.SmeltProgress,
                });
            }
            else if (entity is ChestData c)
            {
                var sc = new SerializableChest() { X = c.Position.X, Y = c.Position.Y, Z = c.Position.Z };
                for (int i = 0; i < ChestData.CHEST_SLOTS; i++)
                {
                    var slot = c.GetSlot(i);
                    if (slot.HasValue)
                    {
                        sc.Slots.Add(
                            new SerializableChestSlot() { Index = i, Stack = SerializableStack.From(slot.Value) });
                    }
                }

                file.Chests.Add(sc);
            }
            else if (entity is DoubleChestData dc)
            {
                var sdc = new SerializableDoubleChest() { X = dc.Position.X, Y = dc.Position.Y, Z = dc.Position.Z };
                for (int i = 0; i < DoubleChestData.CHEST_SLOTS; i++)
                {
                    var slot = dc.GetSlot(i);
                    if (slot.HasValue)
                    {
                        sdc.Slots.Add(new SerializableChestSlot()
                            { Index = i, Stack = SerializableStack.From(slot.Value) });
                    }
                }

                file.DoubleChests.Add(sdc);
            }
            else if (entity is SignData sign)
            {
                file.Signs.Add(new SerializableSign()
                {
                    X = sign.Position.X, Y = sign.Position.Y, Z = sign.Position.Z,
                    Lines = (string[])sign.Lines.Clone(),
                });
            }
            else if (entity is DispenserData disp)
            {
                var sd = new SerializableDispenser() { X = disp.Position.X, Y = disp.Position.Y, Z = disp.Position.Z };
                for (int i = 0; i < DispenserData.SLOTS; i++)
                {
                    if(disp.GetSlot(i) is { } slot)
                    {
                        sd.Slots.Add(new SerializableChestSlot() { Index = i, Stack = SerializableStack.From(slot)});
                    }
                }

                file.Dispensers.Add(sd);
            }
        }

        string path = Path.Combine(worldSavePath, "block_entities.xml");
        var serializer = new XmlSerializer(typeof(BlockEntityFile));
        using var stream = new FileStream(path, FileMode.Create);
        serializer.Serialize(stream, file);
    }

    /// <summary>Refills the registry from block_entities.xml; does nothing if the file doesn't exist.</summary>
    public static void Load(string worldSavePath)
    {
        BlockEntities.Clear();
        string path = Path.Combine(worldSavePath, "block_entities.xml");

        if (!File.Exists(path))
            return;

        var serializer = new XmlSerializer(typeof(BlockEntityFile));
        BlockEntityFile file;
        using (var stream = new FileStream(path, FileMode.Open))
        {
            file = (BlockEntityFile)serializer.Deserialize(stream)!;
        }

        foreach (var entry in file.Furnaces)
        {
            var pos = new Vector3i(entry.X, entry.Y, entry.Z);
            BlockEntities[pos] = new FurnaceData(pos)
            {
                InputSlot = entry.Input?.ToItemStack(),
                FuelSlot = entry.Fuel?.ToItemStack(),
                OutputSlot = entry.Output?.ToItemStack(),
                BurnTimeRemaining = entry.BurnTimeRemaining,
                SmeltProgress = entry.SmeltProgress,
            };
        }

        foreach (var entry in file.Chests)
        {
            var pos = new Vector3i(entry.X, entry.Y, entry.Z);
            var chest = new ChestData(pos);
            foreach (var s in entry.Slots)
            {
                chest.SetSlot(s.Index, s.Stack.ToItemStack());
            }
            BlockEntities[pos] = chest;
        }

        foreach (var entry in file.DoubleChests)
        {
            var pos = new Vector3i(entry.X, entry.Y, entry.Z);
            var dc = new DoubleChestData(pos);
            foreach (var s in entry.Slots)
            {
                dc.SetSlot(s.Index, s.Stack.ToItemStack());
            }
            BlockEntities[pos] = dc;
        }

        foreach (var entry in file.Signs)
        {
            var pos = new Vector3i(entry.X, entry.Y, entry.Z);
            BlockEntities[pos] = new SignData() { Position = pos, Lines = entry.Lines };
        }

        foreach (var entry in file.Dispensers)
        {
            var pos = new Vector3i(entry.X, entry.Y, entry.Z);
            var dispenser = new DispenserData(pos);
            foreach (var s in entry.Slots)
            {
                dispenser.SetSlot(s.Index, s.Stack.ToItemStack());
            }

            BlockEntities[pos] = dispenser;
        }
    }

    public static SignData GetOrCreateSign(Vector3i pos)
    {
        if (BlockEntities.TryGetValue(pos, out var e) && e is SignData s)
            return s;

        var sign = new SignData() { Position = pos };
        BlockEntities[pos] = sign;
        return sign;
    }

    public static SignData? GetSignIfExists(Vector3i pos) =>
        BlockEntities.TryGetValue(pos, out var e) && e is SignData s ? s : null;

    public static IEnumerable<SignData> AllSigns => BlockEntities.Values.OfType<SignData>();
}