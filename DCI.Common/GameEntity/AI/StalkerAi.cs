using DCI.Terrain;

namespace DCI.GameEntity.AI;

/// <summary>Detection, chase and wander come from HostileEntityAi; Stalker runs the fuse and sets IsFuseActive to stop movement</summary>
public class StalkerAi : HostileEntityAi
{
    public bool IsFuseActive { get; set; }

    public StalkerAi(Entity entity) : base(entity)
    {
    }

    public override void Tick(World world)
    {
        if (IsFuseActive)
            return;

        base.Tick(world);
    }
}