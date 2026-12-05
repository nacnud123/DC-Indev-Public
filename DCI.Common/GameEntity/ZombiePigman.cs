using DCI.Core;
using DCI.Rendering;
using DCI.GameEntity.AI;
using DCI.Items;

namespace DCI.GameEntity;

/// <summary>Neutral mob: same humanoid rig and arm animation as Zombie, with pigman assets, AI and drops</summary>
public class ZombiePigman : HumanoidEntity
{
    private static readonly HumanoidRig PigmanRig = new(
        Body: new("Resources/Entities/ZombiePigman/ZombiePigmanBody/ZombiePigmanBody.obj", "Resources/Entities/ZombiePigman/ZombiePigmanBody/ZombiePigmanBody.png"),
        Head: new("Resources/Entities/ZombiePigman/ZombiePigmanHead/ZombiePigmanHead.obj", "Resources/Entities/ZombiePigman/ZombiePigmanHead/Head.png"),
        Leg: new("Resources/Entities/ZombiePigman/ZombiePigmanLeg/ZombiePigmanLeg.obj", "Resources/Entities/ZombiePigman/ZombiePigmanLeg/texture.png"),
        Arm: new("Resources/Entities/ZombiePigman/ZombiePigmanArm/ZombiePigmanArm.obj", "Resources/Entities/ZombiePigman/ZombiePigmanArm/Arm.png"),
        BodyOffset: Vector3.Zero,
        HeadOffset: Vector3.Zero,
        LeftLegOffset: Vector3.Zero,
        RightLegOffset: new(0f, 0f, -0.28f),
        LeftArmOffset: Vector3.Zero,
        RightArmOffset: new(0f, 0f, -0.8f),
        LegPivot: new(0f, 0.72f, 0.14f),
        ArmPivot: new(0f, 1.4f, 0.4f),
        ArmAngle: MathF.PI * 0.5f);

    private static readonly Vector3 SwordShoulder = PigmanRig.ArmPivot + PigmanRig.LeftArmOffset;
    private static readonly Vector3 RightHand = new(0.68f, 1.4f, 0.4f);
    private static readonly Vector3 SwordGrip = new(0.25f, 0.25f, 0f);
    private const float HELD_ITEM_SIZE = 0.6f;
    private const float SWORD_ROLL = MathF.PI / 4f;
    private static readonly ItemStack GoldSword = ItemStack.FromItem(ItemType.GoldSword);

    public override void WriteSave(Saving.SavedEntity saved) => saved.IsAngry = NeutralAi.IsProvoked;

    public override void ReadSave(Saving.SavedEntity saved)
    {
        if (saved.IsAngry)
        {
            NeutralAi.Provoke();
        }
    }

    protected override string? SoundFolder => "ZombiePigman";

    public override bool IsFireImmune => true;

    public NeutralGroupAi NeutralAi => (NeutralGroupAi)CurrentAI!;

    public override float WalkSpeed => 2.3f;

    public ZombiePigman(Vector3 position) : base(position, PigmanRig)
    {
        CurrentAI = new NeutralGroupAi(this);
    }

    protected override void DrawHeldItem(Matrix4x4 baseMvp, float leftArmSwing)
    {
        // The sword turns with its arm about the shoulder
        Matrix4x4 sword = Matrix4x4.CreateTranslation(-SwordGrip) * Matrix4x4.CreateRotationZ(SWORD_ROLL)
                          * Matrix4x4.CreateScale(HELD_ITEM_SIZE / Scale) * Matrix4x4.CreateTranslation(RightHand)
                          * Jointed(Matrix4x4.CreateRotationZ(leftArmSwing), SwordShoulder, Vector3.Zero);
        HeldItemRenderer.Draw(GoldSword, sword * baseMvp);
    }

    public override void TakeDamage(int amount)
    {
        NeutralGroupAi.ProvokeGroup(GameContext.Current.GetWorld, Position);
        base.TakeDamage(amount);

        if (!IsAlive)
        {
            var world = GameContext.Current.GetWorld;
            DropFew(ItemType.CookedPork);
            if (GameContext.Current.GameRandom.Next(20) == 0)
            {
                world.AddEntity(new DroppedItemEntity(Position, ItemStack.FromItem(ItemType.GoldSword)));
            }
        }
    }
}
