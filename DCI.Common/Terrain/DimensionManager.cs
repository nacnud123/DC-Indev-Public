using DCI.Core;
using DCI.Saving;

namespace DCI.Terrain;

public enum Dimension
{
    Overworld,
    Nether
}

public static class DimensionManager
{
    private const int NETHER_SCALE = 8;

    private static World? mOverworld, mNether;
    private static int mSeed;
    private static Dimension mCurrent = Dimension.Overworld;

    private static List<SavedPainting>? sPendingNetherPaintings;
    private static List<SavedEntity>? sPendingNetherEntities;

    public static void Init(World overworld, int seed)
    {
        mOverworld = overworld;
        mSeed = seed;
        mCurrent = Dimension.Overworld;
    }

    public static void SetSavedNether(List<SavedPainting> paintings, List<SavedEntity> entities)
    {
        sPendingNetherPaintings = paintings;
        sPendingNetherEntities = entities;
    }

    /// <summary>Each dimension's paintings and mobs for the save; one never visited this session keeps what it was loaded with.</summary>
    public static (List<SavedPainting> Paintings, List<SavedEntity> Entities) SaveEntities(Dimension dim)
    {
        var world = dim == Dimension.Overworld ? mOverworld : mNether;
        if (world != null)
            return (WorldEntitySerializer.SavePaintings(world.Entities), WorldEntitySerializer.Save(world.Entities));

        return (sPendingNetherPaintings ?? new(), sPendingNetherEntities ?? new());
    }

    private static World GetOrCreateNether()
    {
        if (mNether != null)
            return mNether;

        mNether = CreateNetherWorld();
        if (sPendingNetherPaintings != null)
        {
            WorldEntitySerializer.LoadPaintings(sPendingNetherPaintings, mNether);
        }
        if (sPendingNetherEntities != null)
        {
            WorldEntitySerializer.Load(sPendingNetherEntities, mNether);
        }

        sPendingNetherPaintings = null;
        sPendingNetherEntities = null;
        return mNether;
    }

    public static Dimension CurrentDimension => mCurrent;

    public static void ResumeInNether(Vector3 savedPosition)
    {
        if (mOverworld == null)
            return;

        var nether = GetOrCreateNether();
        nether.PrimeAround(savedPosition, radiusChunks: 2);

        PortalGenerator.FindOrCreatePortal(nether, savedPosition);

        mCurrent = Dimension.Nether;
        GameContext.Current.SwitchActiveWorld(nether, savedPosition);
    }

    public static int SaveInactive()
    {
        var other = mCurrent == Dimension.Overworld ? mNether : mOverworld;
        return other?.SaveModifiedChunks() ?? 0;
    }

    public static void Reset()
    {
        // Releases the inactive world's chunks too, since TeardownWorld only disposes the current one
        if (mCurrent == Dimension.Overworld)
        {
            mNether?.Dispose();
        }
        else
        {
            mOverworld?.Dispose();
        }

        mNether = null;
        mCurrent = Dimension.Overworld;
        sPendingNetherPaintings = null;
        sPendingNetherEntities = null;
    }

    public static void TravelThroughPortal() =>
        TravelTo(mCurrent == Dimension.Overworld ? Dimension.Nether : Dimension.Overworld);

    public static void ReturnToOverworld(Vector3 at)
    {
        if (mCurrent == Dimension.Overworld)
            return;

        mOverworld!.PrimeAround(at, radiusChunks: 1);
        GameContext.Current.SwitchActiveWorld(mOverworld, at);
        mCurrent = Dimension.Overworld;
    }

    private static void TravelTo(Dimension target)
    {
        // Only X/Z scale between dimensions; height is not comparable (Nether floor ~y33, ×8 would leave the world)
        var sourcePos = GameContext.Current.GetPlayer.Position;
        World destination;
        Vector3 scaledPos;

        if (target == Dimension.Nether)
        {
            destination = GetOrCreateNether();
            scaledPos = new Vector3(sourcePos.X / NETHER_SCALE, sourcePos.Y, sourcePos.Z / NETHER_SCALE);
        }
        else
        {
            destination = mOverworld!;
            scaledPos = new Vector3(sourcePos.X * NETHER_SCALE, sourcePos.Y, sourcePos.Z * NETHER_SCALE);
        }

        var linked = PortalGenerator.LinkTarget(destination, scaledPos);
        destination.PrimeAround(linked, radiusChunks: 2);

        var arrival = PortalGenerator.FindOrCreatePortal(destination, linked);
        GameContext.Current.SwitchActiveWorld(destination, arrival);
        mCurrent = target;
    }

    private static World CreateNetherWorld() => CreateNetherWorld(mSeed);

    public static World CreateNetherWorld(int overworldSeed)
    {
        var settings = WorldGenSettings.Build((int)WorldTheme.Hell);
        int netherSeed = overworldSeed * 31 + 17;
        return new World(netherSeed, settings,
            world => new Infinite.GeneratingChunkSource(world, new Infinite.NetherTerrainGenerator(netherSeed),
                Serialization.NetherSaveLocation()));
    }
}
