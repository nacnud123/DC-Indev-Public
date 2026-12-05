using DCI.Items;

namespace DCI.GameEntity;

public class Cow : QuadrupedEntity
{
    private static readonly QuadrupedRig CowRig = new(
        Body: new("Resources/Entities/Cow/CowBody/CowBody.obj", "Resources/Entities/Cow/CowBody/texture.png"),
        Head: new("Resources/Entities/Cow/CowHead/CowHead.obj", "Resources/Entities/Cow/CowHead/Head.png"),
        Leg: new("Resources/Entities/Cow/CowLeg/CowLeg.obj", "Resources/Entities/Cow/CowLeg/Leg.png"),
        BodyOffset: new(-0.0625f, .125f, 0f),
        HeadOffset: new(0.1875f, 0.2625f, 0.03125f),
        LegPivot: new(0.03125f, 0.15f, 0.03125f));

    protected override string? SoundFolder => "Cow";

    public override float Height => 1.3f;

    public Cow(Vector3 position) : base(position, CowRig)
    {
    }

    public override void TakeDamage(int amount)
    {
        base.TakeDamage(amount);
        if (!IsAlive)
        {
            DropFew(ItemType.Leather);
        }
    }

    public bool TryMilk() => true;
}
