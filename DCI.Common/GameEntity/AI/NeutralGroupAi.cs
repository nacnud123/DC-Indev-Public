using DCI.Terrain;

namespace DCI.GameEntity.AI;

/// <summary>Wanders peacefully until provoked, then chases and hits like a zombie</summary>
public class NeutralGroupAi : ZombieAi
{
    public bool IsProvoked { get; private set; }

    private readonly PassiveEntityAi mWander;

    public NeutralGroupAi(Entity entity) : base(entity)
    {
        mWander = new PassiveEntityAi(entity);
    }

    public override void Tick(World world)
    {
        if (!IsProvoked)
        {
            mWander.Tick(world);
            return;
        }
        base.Tick(world);
    }

    public void Provoke() => IsProvoked = true;

    public static void ProvokeGroup(World world, Vector3 center)
    {
        foreach (var e in world.Entities)
        {
            if (e is ZombiePigman zp && (zp.Position - center).LengthSquared() < 1024f)
            {
                zp.NeutralAi.Provoke();
            }
        }
    }
}