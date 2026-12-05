using DCI.Core;
using DCI.Terrain;

namespace DCI.GameEntity.AI;

/// <summary>Ranged attack: within AttackRange with line of sight, shoots arrows instead of closing to melee</summary>
public class SkeletonAi : HostileEntityAi
{
    private const int SHOOT_COOLDOWN = 30;
    private const float ARROW_SPREAD = 0.09f;

    protected override float AttackRange => 10f;

    private int mShootCooldown;
    private readonly Skeleton mSkeleton;

    public SkeletonAi(Skeleton skeleton) : base(skeleton)
    {
        mSkeleton = skeleton;
    }

    protected override void OnAttackEntity(World world, float dist)
    {
        if (mShootCooldown > 0)
        {
            mShootCooldown--;
            return;
        }

        var target = world.NearestPlayerTo(mSkeleton.Position);
        if (target == null)
            return;

        Vector3 playerPos = target.Position;
        Vector3 origin = mSkeleton.Position + new Vector3(0f, mSkeleton.Height * 0.75f, 0f);

        float dx = playerPos.X - origin.X;
        float dy = playerPos.Y + 0.9f - origin.Y - 0.2f;
        float dz = playerPos.Z - origin.Z;
        // Aims higher the farther the target, a simple allowance for the arrow's drop
        float horizDist = MathF.Sqrt(dx * dx + dz * dz) * 0.2f;

        Vector3 dir = Vector3.Normalize(new Vector3(dx, dy + horizDist, dz));
        world.AddEntity(new ArrowEntity(mSkeleton, origin, dir, ARROW_SPREAD));
        GameContext.Current.AudioManager.PlayAudio("Resources/Audio/Bow/BowRelease.ogg", GameContext.Current.AudioManager.SfxVol);

        mShootCooldown = SHOOT_COOLDOWN;
    }
}