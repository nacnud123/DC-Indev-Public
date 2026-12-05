using DCI.Core;
using DCI.Terrain;

namespace DCI.GameEntity.AI;

/// <summary>Melee on top of HostileEntityAi's chase and wander: damage and knockback on a cooldown while in range</summary>
public class ZombieAi : HostileEntityAi
{
    private const int ATTACK_COOLDOWN = 20;
    private const int ATTACK_DAMAGE = 5;

    protected override float AttackRange => 2.5f;

    private int mAttackCooldown;

    public ZombieAi(Entity entity) : base(entity)
    {
    }

    protected override void OnAttackEntity(World world, float dist)
    {
        if (mAttackCooldown > 0)
        {
            mAttackCooldown--;
            return;
        }

        var player = world.NearestPlayerTo(mParentEntity.Position);
        if (player == null)
            return;

        mParentEntity.StartArmSwing();
        GameContext.Current.NotifyArmSwing(mParentEntity);

        int damage = DifficultyRules.ScaleMobDamage(ATTACK_DAMAGE, GameContext.Current.Difficulty);
        if (damage > 0)
        {
            player.AttackFrom(mParentEntity.Position, damage, mParentEntity);
        }

        mAttackCooldown = ATTACK_COOLDOWN;
    }
}