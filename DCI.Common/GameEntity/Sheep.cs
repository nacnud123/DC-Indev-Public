using DCI.Rendering;
using DCI.Core;
using DCI.Items;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.GameEntity;

/// <summary>A sheep: wanders like the pig, can be sheared and dyed, and drops its wool if killed unsheared</summary>
public class Sheep : QuadrupedEntity
{
    protected override string? SoundFolder => "Sheep";
    protected override bool TakesFallDamage => true;
    protected override string HurtKind => "Die";
    public override void WriteSave(Saving.SavedEntity saved)
    {
        saved.IsSheared = IsSheared;
        saved.WoolColor = (int)SheepWoolColor;
    }

    public override void ReadSave(Saving.SavedEntity saved)
    {
        IsSheared = saved.IsSheared;
        if (saved.WoolColor >= 0)
            SheepWoolColor = (WoolColor)saved.WoolColor;
    }

    private static readonly QuadrupedRig SheepRig = new(
        Body: new("Resources/Entities/Sheep/SheepBody/SheepBody.obj", "Resources/Entities/Sheep/SheepBody/texture.png"),
        Head: new("Resources/Entities/Sheep/SheepHead/SheepHead.obj", "Resources/Entities/Sheep/SheepHead/Head.png"),
        Leg: new("Resources/Entities/Sheep/SheepLeg/SheepLeg.obj", "Resources/Entities/Sheep/SheepLeg/Leg.png"),
        BodyOffset: new(0f, 0.125f, 0.032f),
        HeadOffset: new(0.1875f, 0.25f, 0.03125f),
        LegPivot: new(0.03125f, 0.1875f, 0.03125f),
        HeadPivot: new(-0.0625f, 0.0625f, 0f));

    private static readonly ModelAsset WoolBody = new(
        "Resources/Entities/Sheep/SheepBodyWool/SheepBodyWool.obj",
        "Resources/Entities/Sheep/SheepBodyWool/SheepBodyWool.png");

    private readonly IRenderHandle? mBodyWoolModel;

    private int mEatGrassCooldown;

    public enum WoolColor : byte
    {
        White,
        Orange,
        Magenta,
        LightBlue,
        Yellow,
        Lime,
        Pink,
        Gray,
        LightGray,
        Cyan,
        Purple,
        Blue,
        Brown,
        Green,
        Red,
        Black
    }

    public override float Height => 0.9f;

    public bool IsSheared { get; set; }
    
    public WoolColor SheepWoolColor { get; set; }

    public Sheep(Vector3 position) : base(position, SheepRig)
    {
        mBodyWoolModel = LoadPart(WoolBody);
        SheepWoolColor = RollWoolColor(GameContext.Current.GameRandom);
    }

    public override void Tick(World world)
    {
        base.Tick(world);
        TryEatGrass(world);
    }

    /// <summary>The first hit shears instead of damaging (drops wool, sets IsSheared, no damage); later hits are normal and can kill</summary>
    public override void TakeDamage(int amount)
    {
        base.TakeDamage(amount);

        if (!IsAlive && !IsSheared)
        {
            GameContext.Current.GetWorld.AddEntity(new DroppedItemEntity(Position, ItemStack.FromBlock(BlockType.Wool, 1, (byte)SheepWoolColor)));
        }
    }
    
    protected override void DrawBody(Matrix4x4 baseMvp)
    {
        if (IsSheared)
        {
            base.DrawBody(baseMvp);
            return;
        }

        Matrix4x4 woolTransform = Matrix4x4.CreateScale(1.1f) * Matrix4x4.CreateTranslation(Rig.BodyOffset);
        RenderBackend.Current.SetVector3("uTint", WoolColorTable.Get((byte)SheepWoolColor));
        DrawPart(mBodyWoolModel, woolTransform * baseMvp);
        RenderBackend.Current.SetVector3("uTint", Vector3.One);
    }

    private static WoolColor RollWoolColor(Random rng)
    {
        int roll = rng.Next(100);
        if (roll < 82) 
            return WoolColor.White;
        
        if (roll < 87) return
            WoolColor.Gray;
        
        if (roll < 92) return 
            WoolColor.LightGray;
        
        if (roll < 97) 
            return WoolColor.Black;
        
        if (roll < 99) 
            return WoolColor.Brown;
        
        return WoolColor.Pink;
    }

    public void Shear()
    {
        IsSheared = true;
        mEatGrassCooldown = TickSystem.TPS * 30;
    }

    private void TryEatGrass(World world)
    {
        if (!IsSheared || --mEatGrassCooldown > 0)
            return;

        int fx = (int)MathF.Floor(Position.X), fy = (int)MathF.Floor(Position.Y) - 1, fz = (int)MathF.Floor(Position.Z);
        if (world.GetBlock(fx, fy, fz) == BlockType.Grass)
        {
            world.SetBlock(fx, fy, fz, BlockType.Dirt);
            IsSheared = false;
        }

        mEatGrassCooldown = TickSystem.TPS * 30;
    }
}