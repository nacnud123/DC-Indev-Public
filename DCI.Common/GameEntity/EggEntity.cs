using DCI.Core;
using DCI.Items;
using DCI.Terrain;

namespace DCI.GameEntity;

/// <summary>Bursts on impact, with a 1 in 8 chance of hatching a chicken.</summary>
public class EggEntity : ThrownEntityBase
{
    protected override ItemType IconItem => ItemType.Egg;

    public EggEntity(Entity owner) : base(owner) { }

    protected override void OnHitBlock(World world, Vector3i blockPos) => Break(world);
    protected override void OnHitEntity(World world, Entity target) => Break(world);

    private void Break(World world)
    {
        Burst();
        if (GameContext.Current.GameRandom.Next(8) == 0)
        {
            world.AddEntity(new Chicken(Position));
        }
    }
}
