using DCI.GameEntity;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.Rendering;

public sealed class SpawnerMobRenderer : IDisposable
{
    private const int RANGE_CHUNKS = 2;
    private const float MAX_SCALE = 0.4375f;
    private const float FIT = 0.9f;
    private const float SPIN_SECONDS = 4f;

    private readonly Entity?[] mDisplay = new Entity?[BlockMobSpawner.Kinds.Length];

    public void Render(World world, Matrix4x4 view, Matrix4x4 projection, Vector3 cameraPos)
    {
        long periodMs = (long)(SPIN_SECONDS * 1000);
        float spin = Environment.TickCount64 % periodMs / (float)periodMs * MathF.Tau;

        int camCx = (int)MathF.Floor(cameraPos.X) >> 4;
        int camCz = (int)MathF.Floor(cameraPos.Z) >> 4;

        for (int cx = camCx - RANGE_CHUNKS; cx <= camCx + RANGE_CHUNKS; cx++)
        {
            for (int cz = camCz - RANGE_CHUNKS; cz <= camCz + RANGE_CHUNKS; cz++)
            {
                if(world.GetChunk(cx, cz) is not {IsLoaded: true} chunk)
                    continue;

                foreach (var pos in SpawnerIndex.In(chunk))
                {
                    if(world.GetBlock(pos.X, pos.Y, pos.Z) != BlockType.MobSpawner)
                        continue;

                    int kind = Math.Clamp(world.GetMetadata(pos.X, pos.Y, pos.Z), 0, mDisplay.Length - 1);
                    var mob = mDisplay[kind] ??= BlockMobSpawner.Kinds[kind].Make(Vector3.Zero);
                    DrawInCage(world, mob, pos, spin, view, projection);
                }
            }
        }
    }

    private static void DrawInCage(World world, Entity mob, Vector3i pos, float spin, Matrix4x4 view, Matrix4x4 projection)
    {
        var center = new Vector3(pos.X + .5f, pos.Y + .5f, pos.Z + .5f);
        float scale = MathF.Min(MAX_SCALE, FIT / MathF.Max(mob.Height, mob.Width));
        
        mob.Position = center - new Vector3(0f, mob.Height * 0.5f, 0f);
        mob.Yaw = spin;

        var shrink = Matrix4x4.CreateTranslation(-center) * Matrix4x4.CreateScale(scale) *
                     Matrix4x4.CreateTranslation(center);
        mob.Render(world, shrink * view, projection);
    }

    public void Dispose()
    {
        foreach (var mob in mDisplay)
        {
            mob?.Dispose();
        }

        Array.Clear(mDisplay);
    }
}