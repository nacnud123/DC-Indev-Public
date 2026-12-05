using DCI.Items;
using DCI.Terrain;

namespace DCI.GameEntity;

/// <summary>Snowballs deal no damage, only knockback, and burst wherever they hit.</summary>
public class SnowballEntity : ThrownEntityBase
{
    protected override ItemType IconItem => ItemType.Snowball;

    public SnowballEntity(Entity owner) : base(owner) { }

    protected override void OnHitBlock(World world, Vector3i blockPos) => Burst();

    protected override void OnHitEntity(World world, Entity target)
    {
        Vector3 dir = Velocity.LengthSquared() > 0f ? Vector3.Normalize(Velocity) : Vector3.UnitX;
        target.Velocity += new Vector3(dir.X, MathF.Abs(dir.Y) + 0.4f, dir.Z) * 6f;
        Burst();
    }
}
