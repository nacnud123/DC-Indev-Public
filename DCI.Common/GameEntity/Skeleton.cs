using DCI.Rendering;
using DCI.GameEntity.AI;
using DCI.Items;
using DCI.Terrain;

namespace DCI.GameEntity;

/// <summary>Hostile mob that chases and shoots arrows with SkeletonAi, and burns in sunlight; legs and arms share one mesh</summary>
public class Skeleton : HumanoidEntity
{
    private static readonly ModelAsset LegArm = new(
        "Resources/Entities/Skeleton/SkeletonLegArm/SkeletonLegArm.obj",
        "Resources/Entities/Skeleton/SkeletonLegArm/LegArm.png");

    private static readonly HumanoidRig SkeletonRig = new(
        Body: new("Resources/Entities/Skeleton/SkeletonBody/SkeletonBody.obj", "Resources/Entities/Skeleton/SkeletonBody/SkeletonBody.png"),
        Head: new("Resources/Entities/Skeleton/SkeletonHead/SkeletonHead.obj", "Resources/Entities/Skeleton/SkeletonHead/Head.png"),
        Leg: LegArm,
        Arm: LegArm,
        BodyOffset: new(-.04f, 0.188f, 0f),
        HeadOffset: new(0f, 0.375f, 0f),
        LeftLegOffset: new(-0.0244f, 0f, 0.0156f),
        RightLegOffset: new(-0.0244f, 0f, -0.0469f),
        LeftArmOffset: new(0.1864f, 0.1565f, -0.0938f),
        RightArmOffset: new(0.1864f, 0.1565f, 0.0625f),
        LegPivot: new(0.0156f, 0.1875f, 0.0156f),
        ArmPivot: new(0.0156f, 0.1875f, 0.0156f),
        ArmAngle: -MathF.PI / 2f,
        AnimatedArms: false);

    private static readonly Vector3 RightHand = new(0.2f, 0.344f, 0.078f);
    private const float HELD_ITEM_SIZE = 0.6f;
    private const float BOW_ROLL = MathF.PI / 4f;
    private static readonly ItemStack Bow = ItemStack.FromItem(ItemType.Bow);

    protected override string? SoundFolder => "Skeleton";
    protected override bool TakesFallDamage => true;
    protected override bool BurnsInSunlight => true;
    public override SpawnGroup SpawnGroup => SpawnGroup.Hostile;

    public override float Scale => 4f;
    public override float WalkSpeed => 2.2f;

    public Skeleton(Vector3 position) : base(position, SkeletonRig)
    {
        CurrentAI = new SkeletonAi(this);
    }

    protected override void DrawHeldItem(Matrix4x4 baseMvp, float leftArmSwing)
    {
        Matrix4x4 bow = Matrix4x4.CreateTranslation(-0.5f, -0.5f, 0f) * Matrix4x4.CreateRotationZ(BOW_ROLL)
                        * Matrix4x4.CreateRotationY(MathF.PI)
                        * Matrix4x4.CreateScale(HELD_ITEM_SIZE / Scale) * Matrix4x4.CreateTranslation(RightHand);
        HeldItemRenderer.Draw(Bow, bow * baseMvp);
    }

    public override void TakeDamage(int amount)
    {
        base.TakeDamage(amount);
        if (!IsAlive)
        {
            DropFew(ItemType.Arrow);
            DropFew(ItemType.Bone);
        }
    }

}
