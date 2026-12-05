using DCI.Core;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.GameEntity.AI;

/// <summary>Wild wolves wander until hit; tame ones follow their owner, sit on command and fight for them</summary>
public class WolfAi : EntityAi
{
    public enum WolfState
    {
        Wild,
        Angry,
        Tame
    }

    public WolfState State { get; private set; } = WolfState.Wild;
    public string OwnerName { get; private set; } = "";
    public bool IsSitting { get; private set; }
    public Entity? Target { get; private set; }

    private const float FOLLOW_TELEPORT_DIST = 12f;
    private const float FOLLOW_START_DIST = 3f;
    private const float ATTACK_RANGE = 1.8f;
    private const float GIVE_UP_DIST = 24f;
    private const float ALERT_RANGE = 16f;
    private const int ATTACK_COOLDOWN = 20;
    private const int WILD_DAMAGE = 2, TAME_DAMAGE = 4;
    private const int TAME_HEALTH = 20;

    private const float RUN_SPEED = 4.8f;
    private const float CATCH_UP_DIST = 6f;

    private int mAttackCooldown;

    private readonly PassiveEntityAi mWander;

    public WolfAi(Entity entity) : base(entity)
    {
        mWander = new PassiveEntityAi(entity);
    }

    public override void Tick(World world)
    {
        if (mAttackCooldown > 0)
            mAttackCooldown--;

        switch (State)
        {
            case WolfState.Wild:
                mWander.Tick(world);
                break;
            case WolfState.Angry:
                if (!TickChase(world))
                {
                    SetState(WolfState.Wild, null);
                }
                break;
            case WolfState.Tame:
                TickTame(world);
                break;
        }
    }

    public Player? FindOwner(World world) =>
        State == WolfState.Tame ? world.Players.FirstOrDefault(p => p.Name == OwnerName && p.IsAlive) : null;

    public bool IsOwnedBy(Entity e) => State == WolfState.Tame && e is Player p && p.Name == OwnerName;

    private void TickTame(World world)
    {
        if (IsSitting)
        {
            Stop();
            return;
        }

        var owner = FindOwner(world);

        if (Target != null && (owner == null || (Target.Position - owner.Position).Length() < GIVE_UP_DIST) && TickChase(world))
            return;

        Target = null;
        if (owner == null)
        {
            mWander.Tick(world);
            return;
        }

        float dist = (owner.Position - mParentEntity.Position).Length();
        if (dist > FOLLOW_TELEPORT_DIST && owner.IsOnGround)
        {
            TeleportNear(world, owner.Position);
            return;
        }

        if (dist > FOLLOW_START_DIST)
        {
            MoveToward(world, owner.Position, dist > CATCH_UP_DIST ? RUN_SPEED : mParentEntity.WalkSpeed);
        }
        else
        {
            Stop();
        }
    }

    private bool TickChase(World world)
    {
        if (Target is not { IsAlive: true } || (Target.Position - mParentEntity.Position).Length() > GIVE_UP_DIST)
        {
            Target = null;
            return false;
        }

        if ((Target.Position - mParentEntity.Position).Length() > ATTACK_RANGE)
        {
            MoveToward(world, Target.Position, RUN_SPEED);
            return true;
        }

        Stop();
        if (mAttackCooldown > 0)
            return true;

        mAttackCooldown = ATTACK_COOLDOWN;
        int damage = State == WolfState.Tame ? TAME_DAMAGE : WILD_DAMAGE;

        // Only a player's damage depends on difficulty
        if (Target is Player)
            damage = DifficultyRules.ScaleMobDamage(damage, GameContext.Current.Difficulty);

        if (damage > 0)
        {
            Target.AttackFrom(mParentEntity.Position, damage, mParentEntity);
        }
        return true;
    }

    private void MoveToward(World world, Vector3 goal, float speed)
    {
        mCurrentTarget = new Vector3i((int)MathF.Floor(goal.X), (int)MathF.Floor(goal.Y), (int)MathF.Floor(goal.Z));
        mPathRecalculateTimer--;
        if (mPathRecalculateTimer <= 0)
        {
            mPathRecalculateTimer = 20;
            RecalculatePath(world);
        }

        Vector3 to = goal;
        if (mCurrentPath is { Count: > 0 })
        {
            var wp = mCurrentPath.Peek();
            to = new Vector3(wp.X + 0.5f, wp.Y, wp.Z + 0.5f);
            if (MathF.Abs(mParentEntity.Position.X - to.X) < 0.3f && MathF.Abs(mParentEntity.Position.Z - to.Z) < 0.3f)
            {
                mCurrentPath.Pop();
            }
        }

        var flat = new Vector3(to.X - mParentEntity.Position.X, 0, to.Z - mParentEntity.Position.Z);
        if (flat.LengthSquared() < 0.0001f)
            return;

        var dir = Vector3.Normalize(flat);
        float velY = mParentEntity.Velocity.Y;
        if (mParentEntity.IsOnGround && (to.Y > MathF.Floor(mParentEntity.Position.Y) + 0.5f || ShouldJump(world, dir.X, dir.Z)))
            velY = Physics.JUMP_VEL;

        mParentEntity.SetWalkVelocity(dir.X * speed, velY, dir.Z * speed);
        mParentEntity.Yaw = MathF.Atan2(dir.X, dir.Z) - MathF.PI / 2f;
    }

    private void Stop() => mParentEntity.SetWalkVelocity(0, mParentEntity.Velocity.Y, 0);

    private void TeleportNear(World world, Vector3 at)
    {
        int bx = (int)MathF.Floor(at.X), by = (int)MathF.Floor(at.Y), bz = (int)MathF.Floor(at.Z);
        for (int dx = -2; dx <= 2; dx++)
        {
            for (int dz = -2; dz <= 2; dz++)
            {
                if (Math.Abs(dx) < 2 && Math.Abs(dz) < 2)
                    continue;

                int x = bx + dx, z = bz + dz;
                if (!BlockRegistry.IsSolid(world.GetBlock(x, by - 1, z)) || BlockRegistry.IsSolid(world.GetBlock(x, by, z))
                    || BlockRegistry.IsSolid(world.GetBlock(x, by + 1, z)))
                    continue;

                mParentEntity.Position = new Vector3(x + 0.5f, by, z + 0.5f);
                mParentEntity.Velocity = Vector3.Zero;
                mCurrentPath?.Clear();
                return;
            }
        }
    }

    private void SetState(WolfState state, Entity? target)
    {
        bool changed = State != state;
        State = state;
        Target = target;
        if (changed)
        {
            GameContext.Current.NotifyVariantChanged(mParentEntity);
        }
    }

    public bool TryTame(Player player, Random rng)
    {
        if (rng.Next(3) != 0)
            return false;

        OwnerName = player.Name;
        IsSitting = true;
        mParentEntity.Health = TAME_HEALTH;
        mCurrentPath?.Clear();
        SetState(WolfState.Tame, null);
        GameContext.Current.NotifyVariantChanged(mParentEntity);
        return true;
    }

    public void ToggleSitting()
    {
        IsSitting = !IsSitting;
        Target = null;
        mCurrentPath?.Clear();
        Stop();
        GameContext.Current.NotifyVariantChanged(mParentEntity);
    }

    public void OnHurtBy(World world, Entity? attacker)
    {
        if (State == WolfState.Tame)
        {
            if (IsSitting)
            {
                ToggleSitting();
            }

            if (attacker != null && attacker != mParentEntity && !IsOwnedBy(attacker))
                Target = attacker;
            return;
        }

        if (attacker is null or Wolf)
            return;

        foreach (var e in world.Entities)
        {
            if (e is Wolf { IsAlive: true } w && w.WolfAI.State != WolfState.Tame
                && (w.Position - mParentEntity.Position).Length() < ALERT_RANGE)
            {
                w.WolfAI.SetState(WolfState.Angry, attacker);
            }
        }
    }

    public static void AlertOwnedWolves(World world, Player owner, Entity other)
    {
        if (other == owner || !other.IsAlive)
            return;

        foreach (var e in world.Entities)
        {
            if (e is not Wolf { IsAlive: true } w || !w.WolfAI.IsOwnedBy(owner) || w.WolfAI.IsSitting || w == other)
                continue;

            if (other is Wolf ow && ow.WolfAI.IsOwnedBy(owner))
                continue;

            if ((w.Position - owner.Position).Length() < ALERT_RANGE)
                w.WolfAI.Target = other;
        }
    }

    public byte VariantFlags => (byte)((State == WolfState.Tame ? 1 : 0) | (IsSitting ? 2 : 0) | (State == WolfState.Angry ? 4 : 0));

    public void ApplyVariantFlags(int flags)
    {
        State = (flags & 1) != 0 ? WolfState.Tame : (flags & 4) != 0 ? WolfState.Angry : WolfState.Wild;
        IsSitting = (flags & 2) != 0;
    }

    public void LoadTame(string ownerName, bool sitting)
    {
        State = WolfState.Tame;
        OwnerName = ownerName;
        IsSitting = sitting;
    }
}
