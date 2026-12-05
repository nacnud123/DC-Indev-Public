using DCI.Core;
using DCI.Rendering;
using DCI.Terrain;

namespace DCI.GameEntity;

/// <summary>Ghast projectile: flies straight with no gravity and explodes on the first block or entity it touches; a hit sends it back</summary>
public class FireballEntity : Entity
{
    public override bool IsTargetable => false;
    public override bool IsPunchable => true;
    public override float ShadowSize => 0f;

    private const float SPEED = 10f;
    private const int LIFETIME_TICKS = 200;
    private const float BLAST_SIZE = 1f;
    /// <summary>To the mob it strikes: the blast is measured from a mob's centre, so a big one (a ghast is 4 wide) would be out of its reach</summary>
    private const int DIRECT_HIT_DAMAGE = 16;

    /// <summary>Never hit by its own fireball; whoever knocks it back becomes the owner, so it can hit the ghast</summary>
    private Entity? mOwner;
    private int mAge;

    public FireballEntity(Entity? owner, Vector3 position, Vector3 direction)
    {
        mOwner = owner;
        Width = 1f;
        Height = 1f;
        Position = position;
        Velocity = direction * SPEED;
        // Never ticks down (Tick skips the base), so the flame billboard stays on for its whole flight
        FireTimer = float.MaxValue;
        InitShader();
        Model = RenderBackend.Current.LoadModel("Resources/Entities/Ghast/Fireball.obj", "Resources/Entities/Ghast/texture.png");
    }

    public override void Tick(World world)
    {
        if (++mAge > LIFETIME_TICKS)
        {
            IsAlive = false;
            return;
        }

        var step = Velocity * TickSystem.TICK_DURATION;
        float len = step.Length();
        if (len < 1e-4f)
        {
            IsAlive = false;
            return;
        }

        var dir = step / len;
        var center = Position + new Vector3(0f, Height * 0.5f, 0f);

        var blockHit = world.RaycastBlocksOnly(center, dir, len + 0.5f, solidOnly: true);
        if (blockHit.Type == RaycastHitType.Block)
        {
            Position += dir * MathF.Max(0f, blockHit.Distance - 0.5f);
            Explode(world);
            return;
        }

        Position += step;
        var box = GetBoundingBox();

        foreach (var player in world.Players)
        {
            if (player != mOwner && player.IsAlive && player.GetBoundingBox().Intersects(box))
            {
                Explode(world);
                return;
            }
        }

        foreach (var e in world.Entities)
        {
            if (e == mOwner || e == this || !e.IsAlive || !e.IsTargetable)
                continue;

            if (e.GetBoundingBox().Intersects(box))
            {
                // Credited to the owner, so a returned fireball counts as the player's kill
                e.AttackFrom(Position, DIRECT_HIT_DAMAGE, mOwner);
                Explode(world);
                return;
            }
        }
    }

    protected override bool OnPunched(Entity? attacker)
    {
        if (attacker == null || !IsAlive || IsRemoteProxy)
            return false;

        // From the eyes through the fireball: the way they were looking when they hit it, and the same on a server
        var eye = attacker.Position + new Vector3(0f, attacker.Height * EYE_HEIGHT, 0f);
        var dir = Position + new Vector3(0f, Height * 0.5f, 0f) - eye;
        if (dir.LengthSquared() < 1e-6f)
            return false;

        Velocity = Vector3.Normalize(dir) * SPEED;
        mOwner = attacker;
        mAge = 0;
        return true;
    }

    private const float EYE_HEIGHT = 0.9f;

    private void Explode(World world)
    {
        IsAlive = false;
        ExplosionUtil.Trigger(world, Position + new Vector3(0f, Height * 0.5f, 0f), BLAST_SIZE, mOwner);
    }
}
