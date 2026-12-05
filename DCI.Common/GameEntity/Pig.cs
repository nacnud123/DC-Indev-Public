using DCI.Rendering;
using DCI.Core;
using DCI.Items;
using DCI.Terrain;

namespace DCI.GameEntity;

/// <summary>A pig: wanders with PassiveEntityAi, animates each body part, and drops pork when killed.</summary>
public class Pig : QuadrupedEntity
{
    private static readonly QuadrupedRig PigRig = new(
        Body: new("Resources/Entities/Pig/PigBody/PigBody.obj", "Resources/Entities/Pig/PigBody/texture.png"),
        Head: new("Resources/Entities/Pig/PigHead/PigHead.obj", "Resources/Entities/Pig/PigHead/Head.png"),
        Leg: new("Resources/Entities/Pig/PigLeg/PigLeg.obj", "Resources/Entities/Pig/PigLeg/Leg.png"),
        BodyOffset: new(-0.0625f, .062f, 0f),
        HeadOffset: new(0.1875f, 0.2f, 0.03125f),
        LegPivot: new(0.03125f, 0.0875f, 0.03125f),
        HeadPivot: new(-0.0625f, 0.0625f, 0f));

    private static readonly ModelAsset SaddledBody =
        new(PigRig.Body.Model, "Resources/Entities/Pig/PigBody/texture_sadle.png");

    private readonly IRenderHandle? mSaddledBodyModel;

    protected override string? SoundFolder => "Pig";
    protected override string HurtKind => "Die";
    protected override bool TakesFallDamage => true;
    public override void WriteSave(Saving.SavedEntity saved) => saved.IsSaddled = IsSaddled;
    public override void ReadSave(Saving.SavedEntity saved) => IsSaddled = saved.IsSaddled;

    public override float Height => 0.9f;
    public bool IsSaddled;

    public override Vector3 RiderOffset => new(0f, .75f, 0f);

    public Pig(Vector3 position) : base(position, PigRig)
    {
        mSaddledBodyModel = LoadPart(SaddledBody);
    }

    public override void TakeDamage(int amount)
    {
        base.TakeDamage(amount);

        if (!IsAlive)
        {
            DropFew(ItemType.RawPork);

            if (IsSaddled)
            {
                GameContext.Current.GetWorld.AddEntity(new DroppedItemEntity(Position, ItemStack.FromItem(ItemType.Saddle)));
            }
        }
    }

    protected override void DrawBody(Matrix4x4 baseMvp) =>
        DrawPart(IsSaddled ? mSaddledBodyModel : BodyModel, Matrix4x4.CreateTranslation(Rig.BodyOffset) * baseMvp);

    protected override void Fall(World world, float dist)
    {
        if (FallDamage(dist) <= 0)
            return;

        // Hog Wild: the rider's client runs a ridden pig, so this reaches the right player
        if (Rider is Player rider)
        {
            Achievements.Trigger(rider, AchievementId.FlyPig);
        }
        base.Fall(world, dist);
    }
}
