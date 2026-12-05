using DCI.GameEntity.AI;
using DCI.Items;
using DCI.Terrain;

namespace DCI.GameEntity;

/// <summary>Hostile mob that chases and attacks with ZombieAi, and burns in direct sunlight</summary>
public class Zombie : HumanoidEntity
{
    private static readonly HumanoidRig ZombieRig = new(
        Body: new("Resources/Entities/Zombie/ZombieBody/ZombieBody.obj", "Resources/Entities/Zombie/ZombieBody/ZombieBody.png"),
        Head: new("Resources/Entities/Zombie/ZombieHead/ZombieHead.obj", "Resources/Entities/Zombie/ZombieHead/Head.png"),
        Leg: new("Resources/Entities/Zombie/ZombieLeg/ZombieLeg.obj", "Resources/Entities/Zombie/ZombieLeg/Leg.png"),
        Arm: new("Resources/Entities/Zombie/ZombieArm/ZombieArm.obj", "Resources/Entities/Zombie/ZombieArm/Arm.png"),
        BodyOffset: new(-0.06f, 0.188f, 0f),
        HeadOffset: new(-0.019f, 0.375f, 0f),
        LeftLegOffset: new(-0.06f, 0f, 0f),
        RightLegOffset: new(-0.06f, 0f, -0.061f),
        LeftArmOffset: new(-0.03f, 0.12f, -0.1f),
        RightArmOffset: new(-0.03f, 0.12f, 0.03f),
        LegPivot: new(0f, 0.1875f, 0f),
        ArmPivot: new(0f, 0.1875f, 0f),
        ArmAngle: MathF.PI * 0.5f);

    protected override string? SoundFolder => "Zombie";
    protected override bool TakesFallDamage => true;
    protected override string HurtKind => "Hit";
    protected override bool BurnsInSunlight => true;
    public override SpawnGroup SpawnGroup => SpawnGroup.Hostile;

    public override float Scale => 4f;
    public override float WalkSpeed => 2.5f;

    public Zombie(Vector3 position) : base(position, ZombieRig)
    {
        CurrentAI = new ZombieAi(this);
    }

    public override void TakeDamage(int amount)
    {
        base.TakeDamage(amount);
        if (!IsAlive)
        {
            DropFew(ItemType.Feather);
        }
    }

}
