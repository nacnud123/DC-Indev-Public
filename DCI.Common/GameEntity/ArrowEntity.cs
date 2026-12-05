using DCI.Core;
using DCI.Items;
using DCI.Rendering;
using DCI.Terrain;

namespace DCI.GameEntity;

/// <summary>Bow projectile with its own raycast flight; sticks into blocks and can be picked back up.</summary>
public class ArrowEntity : Entity
{
    public override bool IsTargetable => false;
    public override float ShadowSize => 0f;

    public const float SPEED = 0.6f;
    private const float SPREAD = 0.0075f;
    private const float DRAG_AIR = 0.99f;
    private const float DRAG_WATER = 0.80f;
    private const float GRAVITY = 0.02f;
    private const int ARROW_DAMAGE = 4;
    private const int DESPAWN_TICKS = 1200;
    private const int SHAKE_TICKS = 7;
    private const int OWNER_GRACE = 5;
    private const float PICKUP_RADIUS = 1.5f;

    private const string TEXTURE_PATH = "Resources/arrows.png";

    private const float SCALE = 0.05625f;
    private const float STUCK_TIP_PX = 4f;

    private static IRenderHandle? sMesh;
    private static int sVertexCount;
    private static bool sMeshReady;
    private static IRenderHandle? sTexture;

    private readonly Entity mOwner;
    private bool mIsInGround;
    private Vector3i mStuckBlock;
    private BlockType mStuckBlockType;
    private Vector3 mEmbedVelocity;
    private int mTicksInGround;
    private int mTicksInAir;
    private int mArrowShake;
    private Vector3 mFacing;

    public ArrowEntity(Entity owner)
    {
        mOwner = owner;
        Width = 0.5f;
        Height = 0.5f;

        var player = owner as Player;

        float yawDeg = player != null ? player.Camera.Yaw : float.RadiansToDegrees(owner.Yaw);
        float pitchDeg = player != null ? player.Camera.Pitch : 0f;
        float yawRad = float.DegreesToRadians(yawDeg);
        float pitchRad = float.DegreesToRadians(pitchDeg);

        Position = player != null ? player.Camera.Position : owner.Position;

        float dirX = MathF.Cos(pitchRad) * MathF.Cos(yawRad);
        float dirY = MathF.Sin(pitchRad);
        float dirZ = MathF.Cos(pitchRad) * MathF.Sin(yawRad);

        Position += new Vector3(dirX * 0.3f, dirY * 0.3f, dirZ * 0.3f);

        SetHeading(dirX, dirY, dirZ);
    }

    public ArrowEntity(Entity owner, Vector3 origin, Vector3 direction, float spread = SPREAD)
    {
        mOwner = owner;
        Width = 0.5f;
        Height = 0.5f;

        Position = origin + direction * 0.3f;
        SetHeading(direction.X, direction.Y, direction.Z, spread);
    }

    private static void EnsureMesh()
    {
        if (sMeshReady)
            return;

        sTexture = RenderBackend.Current.LoadTexture(TEXTURE_PATH);

        const float SU0 = 0f, SU1 = 16f / 32f;
        const float SV0 = 1f, SV1 = 1f - 5f / 32f;
        var v = new List<float>();

        // Small offset so the crossed shaft quads don't z fight
        const float O = 0.01f;

        // The shaft is two double sided quads crossed in an X, so it reads from any angle
        Quad(v, -8, -2, -O, SU0, SV0, 8, -2, -O, SU1, SV0, 8, 2, -O, SU1, SV1, -8, 2, -O, SU0, SV1, 0, 0, 1);
        Quad(v, -8, 2, O, SU0, SV0, 8, 2, O, SU1, SV0, 8, -2, O, SU1, SV1, -8, -2, O, SU0, SV1, 0, 0, -1);

        Quad(v, -8, O, -2, SU0, SV0, 8, O, -2, SU1, SV0, 8, O, 2, SU1, SV1, -8, O, 2, SU0, SV1, 0, 1, 0);
        Quad(v, -8, -O, 2, SU0, SV0, 8, -O, 2, SU1, SV0, 8, -O, -2, SU1, SV1, -8, -O, -2, SU0, SV1, 0, -1, 0);

        const float CU0 = 0f, CU1 = 5f / 32f;
        const float CV0 = 1f - 5f / 32f, CV1 = 1f - 10f / 32f;
        Quad(v, -5, -2, -2, CU0, CV0, -5, -2, 2, CU1, CV0, -5, 2, 2, CU1, CV1, -5, 2, -2, CU0, CV1, -1, 0, 0);

        float[] arr = v.ToArray();
        sVertexCount = arr.Length / 8;

        sMesh = RenderBackend.Current.CreateMesh(arr, sVertexCount);

        sMeshReady = true;
    }

    private static void Quad(List<float> v,
        float x0, float y0, float z0, float u0, float w0,
        float x1, float y1, float z1, float u1, float w1,
        float x2, float y2, float z2, float u2, float w2,
        float x3, float y3, float z3, float u3, float w3,
        float nx, float ny, float nz)
    {
        V(v, x0, y0, z0, u0, w0, nx, ny, nz);
        V(v, x1, y1, z1, u1, w1, nx, ny, nz);
        V(v, x2, y2, z2, u2, w2, nx, ny, nz);
        V(v, x0, y0, z0, u0, w0, nx, ny, nz);
        V(v, x2, y2, z2, u2, w2, nx, ny, nz);
        V(v, x3, y3, z3, u3, w3, nx, ny, nz);
    }

    private static void V(List<float> v, float x, float y, float z, float u, float w, float nx, float ny, float nz)
    {
        v.Add(x); v.Add(y); v.Add(z); v.Add(u); v.Add(w); v.Add(nx); v.Add(ny); v.Add(nz);
    }

    public static void DisposeMesh()
    {
        if (!sMeshReady)
            return;

        sMesh?.Dispose();
        sMesh = null;
        sTexture?.Dispose();
        sTexture = null;
        sMeshReady = false;
    }

    private static Matrix4x4 FacingBasis(Vector3 facing)
    {
        // A basis along mFacing; UnitZ is the up reference when facing is near vertical
        Vector3 fwd = facing.LengthSquared() > 0f ? Vector3.Normalize(facing) : Vector3.UnitX;
        Vector3 up = MathF.Abs(Vector3.Dot(fwd, Vector3.UnitY)) > 0.99f ? Vector3.UnitZ : Vector3.UnitY;
        Vector3 right = Vector3.Normalize(Vector3.Cross(fwd, up));
        up = Vector3.Normalize(Vector3.Cross(right, fwd));

        return new Matrix4x4(
            fwd.X,   fwd.Y,   fwd.Z,   0,
            up.X,    up.Y,    up.Z,    0,
            right.X, right.Y, right.Z, 0,
            0,       0,       0,       1);
    }

    public static void DrawStuck(Vector3 point, Vector3 inward, float modelScale, Matrix4x4 partToClip)
    {
        EnsureMesh();

        if (!sMeshReady || sMesh == null)
            return;

        Matrix4x4 mvp =
            Matrix4x4.CreateTranslation(-STUCK_TIP_PX, 0f, 0f)
            * Matrix4x4.CreateScale(SCALE / modelScale)
            * FacingBasis(inward)
            * Matrix4x4.CreateTranslation(point)
            * partToClip;

        RenderBackend.Current.DrawMesh(sMesh, sTexture, mvp, doubleSided: true);
    }

    private void SetHeading(float vx, float vy, float vz, float spread = SPREAD)
    {
        float len = MathF.Sqrt(vx * vx + vy * vy + vz * vz);
        if (len > 0f)
        {
            vx /= len;
            vy /= len;
            vz /= len;
        }

        var rng = GameContext.Current.GameRandom;
        vx += ((float)rng.NextDouble() * 2f - 1f) * spread;
        vy += ((float)rng.NextDouble() * 2f - 1f) * spread;
        vz += ((float)rng.NextDouble() * 2f - 1f) * spread;

        Velocity = new Vector3(vx * SPEED, vy * SPEED, vz * SPEED);
        UpdateOrientation();
    }

    private void UpdateOrientation()
    {
        if (Velocity.LengthSquared() > 0f)
            mFacing = Vector3.Normalize(Velocity);
    }

    public override void Tick(World world)
    {
        if (mArrowShake > 0)
            mArrowShake--;

        if (mIsInGround)
        {
            TickStuck(world);
        }
        else
        {
            TickFlying(world);
        }
    }

    private void TickStuck(World world)
    {
        if (world.GetBlock(mStuckBlock.X, mStuckBlock.Y, mStuckBlock.Z) == mStuckBlockType)
        {
            mTicksInGround++;
            if (mTicksInGround >= DESPAWN_TICKS)
                IsAlive = false;

            TryPickup();
            return;
        }

        mIsInGround = false;
        var rng = GameContext.Current.GameRandom;
        Velocity = new Vector3(
            mEmbedVelocity.X * (float)rng.NextDouble() * 0.2f,
            mEmbedVelocity.Y * (float)rng.NextDouble() * 0.2f,
            mEmbedVelocity.Z * (float)rng.NextDouble() * 0.2f);
        mTicksInGround = 0;
        mTicksInAir = 0;
    }

    /// <summary>Raycasts against blocks and targetable entities over this tick's travel distance, picking whichever hit is closer</summary>
    private void TickFlying(World world)
    {
        mTicksInAir++;

        float speed = Velocity.Length();
        Vector3 dir = speed > 0f ? Velocity / speed : Vector3.Zero;

        var blockHit = world.Raycast(Position, dir, speed, solidOnly: true);

        Entity? hitEntity = null;
        float hitEntityDist = float.MaxValue;

        // The player is checked separately, since players aren't in world.Entities
        var player = world.NearestPlayerTo(Position);
        if (player != null && (player != mOwner || mTicksInAir >= OWNER_GRACE))
        {
            if (player.IsTargetable && player.IsAlive
                                    && player.IsLookedAt(Position, dir, speed + 1f, out float playerDist)
                                    && playerDist <= speed + 1f)
            {
                hitEntity = player;
                hitEntityDist = playerDist;
            }
        }

        foreach (var entity in world.Entities)
        {
            if (entity == this) continue;
            if (entity == mOwner && mTicksInAir < OWNER_GRACE) continue;
            if (!entity.IsTargetable || !entity.IsAlive) continue;

            if (entity.IsLookedAt(Position, dir, speed + 1f, out float dist)
                && dist < hitEntityDist && dist <= speed + 1f)
            {
                hitEntity = entity;
                hitEntityDist = dist;
            }
        }

        // An entity hit only wins over a block hit if it's actually closer along the ray
        bool entityCloser = hitEntity != null
                            && (blockHit.Type != RaycastHitType.Block || hitEntityDist < blockHit.Distance);

        if (entityCloser)
        {
            int damage = hitEntity is Player && mOwner is not Player
                ? DifficultyRules.ScaleMobDamage(ARROW_DAMAGE, GameContext.Current.Difficulty)
                : ARROW_DAMAGE;
            if (damage > 0 && hitEntity!.AttackFrom(hitEntity.Position - dir, damage, mOwner)
                           && hitEntity is Player && !GameContext.Current.IsCreative)
            {
                hitEntity.StuckArrows++;
            }
            IsAlive = false;
            return;
        }

        if (blockHit.Type == RaycastHitType.Block)
        {
            mStuckBlock = blockHit.BlockPos;
            mStuckBlockType = world.GetBlock(mStuckBlock.X, mStuckBlock.Y, mStuckBlock.Z);
            Position = Position + dir * blockHit.Distance;
            mEmbedVelocity = Velocity;
            Velocity = Vector3.Zero;
            mIsInGround = true;
            mArrowShake = SHAKE_TICKS;
            float dist = world.DistanceToNearestPlayer(Position);
            int vol = Proximity(dist, 20f, GameContext.Current.AudioManager.SfxVol);
            GameContext.Current.AudioManager.PlayAudio("Resources/Audio/Bow/ArrowHit.ogg", vol);
            return;
        }

        Position += Velocity;

        float drag = world.GetBlock(
            (int)MathF.Floor(Position.X),
            (int)MathF.Floor(Position.Y),
            (int)MathF.Floor(Position.Z)) == BlockType.Water
            ? DRAG_WATER
            : DRAG_AIR;

        Velocity = new Vector3(Velocity.X * drag, Velocity.Y * drag - GRAVITY, Velocity.Z * drag);
        UpdateOrientation();
    }

    private void TryPickup()
    {
        if (mArrowShake > 0) return;

        // Local player only; the server handles pickup for everyone else
        var player = GameContext.Current.GetPlayer;
        if (player == null) return;
        if ((player.Position - Position).LengthSquared() > PICKUP_RADIUS * PICKUP_RADIUS) return;

        var inv = GameContext.Current.PlayerInventory;
        if (inv != null && inv.TryAdd(ItemStack.FromItem(ItemType.Arrow, 1)))
        {
            GameContext.Current.AudioManager.PlayPickupSound();
            IsAlive = false;
        }
    }

    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        // Built on first draw, since a headless host fires arrows too and has no GL
        EnsureMesh();

        if (!sMeshReady || sMesh == null)
            return;

        var rot = FacingBasis(mFacing);

        float shakeDeg = mArrowShake > 0 ? -MathF.Sin(mArrowShake * 3f) * mArrowShake : 0f;

        Matrix4x4 mvp =
            Matrix4x4.CreateScale(SCALE)
            * Matrix4x4.CreateRotationX(float.DegreesToRadians(shakeDeg))
            * rot
            * Matrix4x4.CreateTranslation(Position)
            * view
            * projection;

        if (sMesh != null)
        {
            RenderBackend.Current.DrawMesh(sMesh, sTexture, mvp, doubleSided: true);
        }
    }

    public override void Dispose()
    {
    }
}
