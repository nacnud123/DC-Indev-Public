using DCI.GameEntity;
using DCI.Net;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.Core;

public enum WeatherState
{
    Clear,
    Rain,
    Thunder
}

public class WeatherSystem
{
    private static WeatherState mState = WeatherState.Clear;
    private static int mTicksRemaining = TickSystem.TPS * 6000;
    private static readonly Random mRng = new();

    public static WeatherState State => mState;
    public static bool IsStorming => mState != WeatherState.Clear;

    public static int TicksRemaining => mTicksRemaining;

    public static void LoadState(WeatherState state, int ticksRemaining)
    {
        mState = state;
        mTicksRemaining = ticksRemaining > 0 ? ticksRemaining : RollDuration(state);
    }

    private static int RollDuration(WeatherState state) => state == WeatherState.Clear
        ? mRng.Next(TickSystem.TPS * 600, TickSystem.TPS * 9000)
        : mRng.Next(TickSystem.TPS * 600, TickSystem.TPS * 1200);

    public static void Tick(World world)
    {
        if (--mTicksRemaining > 0)
        {
            TickEffects(world);
            return;
        }

        mState = mState == WeatherState.Clear
            ? (mRng.Next(4) == 0 ? WeatherState.Thunder : WeatherState.Rain)
            : WeatherState.Clear;

        mTicksRemaining = RollDuration(mState);
    }

    public static bool IsPrecipAt(World world, int wx, int wz)
    {
        if (mState == WeatherState.Clear || world.IsNether)
            return false;

        return !BiomeRegistry.Get((BiomeType)world.GetBiome(wx, wz)).IsDry;
    }

    public static bool IsSnowingAt(World world, int wx, int wz) =>
        IsPrecipAt(world, wx, wz) && BiomeRegistry.Get((BiomeType)world.GetBiome(wx, wz)).IsCold;

    public static float StormBlendFactor() =>
        mState switch
        {
            WeatherState.Thunder => 0.85f, 
            WeatherState.Rain => 0.5f, 
            _ => 0f
        };

    public static void DebugSetState(WeatherState state)
    {
        mState = state;
        mTicksRemaining = RollDuration(state);
    }

    private static void TickEffects(World world)
    {
        foreach (var player in world.Players)
        {
            TickEffectsAround(world, player.Position);
        }
    }

    private static void TickEffectsAround(World world, Vector3 center)
    {
        const int RADIUS = 32, SAMPLES = 40;

        if (mState == WeatherState.Thunder && mRng.Next(TickSystem.TPS * 100) == 0)
        {
            TryStrikeLightning(world, center);
        }

        for (int i = 0; i < SAMPLES; i++)
        {
            int x = (int)center.X + mRng.Next(-RADIUS, RADIUS + 1);
            int z = (int)center.Z + mRng.Next(-RADIUS, RADIUS + 1);
            if (!IsPrecipAt(world, x, z))
                continue;

            int y = TopSurfaceY(world, x, z);
            if (y < 0)
                continue;

            var surfaceBlock = world.GetBlock(x, y, z);
            if (surfaceBlock == BlockType.Fire)
            {
                world.SetBlock(x, y, z, BlockType.Air);
                world.SetChunkAsModified(x, y, z);
                GameContext.Current?.PlayEffect(EffectId.Extinguish, new Vector3i(x, y, z), 0);
                continue;
            }

            if (!IsSnowingAt(world, x, z) || mRng.Next(16) != 0)
                continue;

            if (surfaceBlock == BlockType.Water && world.GetMetadata(x, y, z) == 0)
            {
                world.SetBlock(x, y, z, BlockType.Ice);
                world.SetChunkAsModified(x, y, z);
            }
            else if (BlockRegistry.IsSolid(surfaceBlock) && world.GetBlock(x, y + 1, z) == BlockType.Air)
            {
                world.SetBlock(x, y + 1, z, BlockType.SnowLayer);
                world.SetChunkAsModified(x, y, z);
            }
        }
    }

    private static void TryStrikeLightning(World world, Vector3 playerPos)
    {
        const int RADIUS = 32;
        int x = (int)playerPos.X + mRng.Next(-RADIUS, RADIUS + 1);
        int z = (int)playerPos.Z + mRng.Next(-RADIUS, RADIUS + 1);

        if (!IsPrecipAt(world, x, z))
            return;

        int y = TopSurfaceY(world, x, z);
        if (y < 0)
            return;

        world.AddEntity(new LightningBoltEntity() { Position = new Vector3(x + 0.5f, y + 1, z + 0.5f) });
    }

    /// <summary>The top non air block whose air above sees the sky (a solid block's own sky light is 0)</summary>
    private static int TopSurfaceY(World world, int x, int z)
    {
        for (int y = Chunk.HEIGHT - 1; y >= 0; y--)
        {
            if (world.GetBlock(x, y, z) == BlockType.Air)
                continue;

            return world.GetSkyLight(x, y + 1, z) >= 15 ? y : -1;
        }

        return -1;
    }

    public static void ClearStorm()
    {
        mState = WeatherState.Clear;
    }
}