using DCI.Core;
using DCI.Net;
using DCI.Rendering;
using DCI.Terrain;

namespace DCI.GameEntity;

public class LightningBoltEntity : Entity
{
    private const int SEGMENTS = 14, FLOATS_PER_VERTEX = 7;
    private const float SEGMENT_HEIGHT = 9f;
    private static readonly Vector4 CoreColor = new(1f, 0.99f, 0.94f, 1f);
    private static readonly Vector4 HaloColor = new(1f, 0.75f, 0.55f, 0.45f);
    private static readonly Vector4 OuterHaloColor = new(1f, 0.75f, 0.55f, 0.18f);

    public override bool IsTargetable => false;
    public override float ShadowSize => 0f;
    protected override bool CanBeAttacked => false;

    public static int SkyFlashTicks;

    public static Vector3 FlashSky(Vector3 color) =>
        Vector3.Lerp(color, new Vector3(1f, 0.92f, 0.82f), MathF.Min(SkyFlashTicks, 1) * 0.45f);

    private readonly bool mIsVisualOnly;
    private readonly Random mRandom = new();
    private bool mHasStruck;

    private int mFlash = 2;
    private int mStrikesLeft;
    private int mShapeSeed;
    private float[] mVerts = [];
    private int mVertexCount;

    public LightningBoltEntity() : this(false)
    {
    }

    private LightningBoltEntity(bool visualOnly)
    {
        mIsVisualOnly = visualOnly;
        mStrikesLeft = mRandom.Next(1, 4);
        mShapeSeed = mRandom.Next();
    }

    public static LightningBoltEntity Visual(Vector3 position) => new(true) { Position = position };

    public override void Tick(World world)
    {
        if (!mHasStruck)
        {
            mHasStruck = true;
            if (!mIsVisualOnly)
            {
                Strike(world);
            }
            
            GameContext.Current?.AudioManager?.PlayAudio($"Resources/Audio/Weather/thunder{mRandom.Next(1, 4)}.ogg",
                GameContext.Current.AudioManager.SfxVol);
        }

        if (--mFlash < 0)
        {
            if (mStrikesLeft == 0)
            {
                IsAlive = false;
                return;
            }

            if (mFlash < -mRandom.Next(10))
            {
                mStrikesLeft--;
                mFlash = 1;
                mShapeSeed = mRandom.Next();
                mVertexCount = 0;
            }
        }

        if (mFlash >= 0)
            SkyFlashTicks = 2;
    }

    private void Strike(World world)
    {
        var strike = new Vector3i((int)MathF.Floor(Position.X), (int)MathF.Floor(Position.Y),
            (int)MathF.Floor(Position.Z));
        if (world.GetBlock(strike.X, strike.Y, strike.Z) == BlockType.Air)
        {
            world.SetBlock(strike.X, strike.Y, strike.Z, BlockType.Fire);
        }

        foreach (var e in world.Entities)
        {
            if (Vector3.DistanceSquared(e.Position, Position) < 9f)
            {
                e.TakeDamage(5);
                e.OnStruckByLightning();
            }
        }

        GameContext.Current?.PlayEffect(EffectId.Lightning, strike, 0);
    }

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        if (mFlash < 0)
            return;

        if (mVertexCount == 0)
        {
            BuildMesh();
        }

        RenderBackend.Current.DrawGlow(mVerts, mVertexCount, Matrix4x4.CreateTranslation(Position) * view * projection);
    }

    private void BuildMesh()
    {
        var verts = new List<float>();
        var rng = new Random(mShapeSeed);

        var main = new Vector3[SEGMENTS + 1];
        float angle = rng.NextSingle() * MathF.Tau;
        for (int i = 1; i <= SEGMENTS; i++)
        {
            angle += MathF.PI * (0.55f + rng.NextSingle() * 0.45f) * (rng.Next(2) * 2 - 1);
            float step = 2f + rng.NextSingle() * 3f;
            var prev = main[i - 1];
            main[i] = new Vector3(prev.X + MathF.Cos(angle) * step, i * SEGMENT_HEIGHT, prev.Z + MathF.Sin(angle) * step);
        }

        for (int i = 0; i < SEGMENTS; i++)
        {
            AddLayers(verts, main[i], main[i + 1], 1f, 1f);
        }

        int forks = rng.Next(2, 5);
        for (int f = 0; f < forks; f++)
        {
            var p = main[rng.Next(4, SEGMENTS - 1)];
            float outAngle = rng.NextSingle() * MathF.Tau;
            var outward = new Vector3(MathF.Cos(outAngle), 0f, MathF.Sin(outAngle));
            int steps = rng.Next(3, 7);

            for (int i = 0; i < steps; i++)
            {
                var next = p + outward * (2f + rng.NextSingle() * 3f)
                             + new Vector3(rng.NextSingle() * 3f - 1.5f, -SEGMENT_HEIGHT * (0.5f + rng.NextSingle() * 0.4f), rng.NextSingle() * 3f - 1.5f);
                AddLayers(verts, next, p, 0.6f * (1f - (i + 1f) / steps), 0.6f * (1f - (float)i / steps));
                p = next;
            }
        }

        mVerts = verts.ToArray();
        mVertexCount = verts.Count / FLOATS_PER_VERTEX;
    }

    private static void AddLayers(List<float> verts, Vector3 bottom, Vector3 top, float lower, float upper)
    {
        AddTube(verts, bottom, 1.2f * lower, top, 1.2f * upper, OuterHaloColor);
        AddTube(verts, bottom, 0.45f * lower, top, 0.45f * upper, HaloColor);
        AddTube(verts, bottom, 0.12f * lower + 0.04f, top, 0.12f * upper + 0.04f, CoreColor);
    }

    private static void AddTube(List<float> verts, Vector3 lower, float lr, Vector3 upper, float ur, Vector4 color)
    {
        ReadOnlySpan<(float X, float Z)> corners = [(-1, -1), (1, -1), (1, 1), (-1, 1), (-1, -1)];

        for (int side = 0; side < 4; side++)
        {
            var (ax, az) = corners[side];
            var (bx, bz) = corners[side + 1];
            var lowerA = lower + new Vector3(ax * lr, 0f, az * lr);
            var upperA = upper + new Vector3(ax * ur, 0f, az * ur);
            var lowerB = lower + new Vector3(bx * lr, 0f, bz * lr);
            var upperB = upper + new Vector3(bx * ur, 0f, bz * ur);

            Put(verts, lowerA, color);
            Put(verts, upperA, color);
            Put(verts, lowerB, color);
            Put(verts, upperA, color);
            Put(verts, upperB, color);
            Put(verts, lowerB, color);
        }
    }

    private static void Put(List<float> verts, Vector3 p, Vector4 color)
    {
        verts.Add(p.X);
        verts.Add(p.Y);
        verts.Add(p.Z);
        verts.Add(color.X);
        verts.Add(color.Y);
        verts.Add(color.Z);
        verts.Add(color.W);
    }
}