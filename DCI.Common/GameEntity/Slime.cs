using DCI.Core;
using DCI.Rendering;
using DCI.GameEntity.AI;
using DCI.Items;
using DCI.Terrain;

namespace DCI.GameEntity;

public class Slime : Entity
{
    public override bool IsMonster => true;
    public override bool CanDespawn => true;
    /// <summary>Size is read back by the save table, since the constructor needs it</summary>
    public override void WriteSave(Saving.SavedEntity saved) => saved.SlimeSize = mSize;

    protected override string? SoundFolder => "Slime";

    public override bool IsPhysicallySolid => true;

    private readonly int mSize;
    public int Size => mSize;

    public override float Width => 0.5f * mSize;
    public override float Height => 0.5f * mSize;
    public override float Scale => mSize;
    public override int Health { get; set; }

    public Slime(Vector3 position, int size)
    {
        Position = position;
        mSize = size;
        Health = size * size;
        InitShader();
        Model = RenderBackend.Current.LoadModel("Resources/Entities/Slime/Slime.obj", "Resources/Entities/Slime/texture.png");
        CurrentAI = new SlimeAi(this);
    }

    /// <summary>The outer shell is see-through, so the face and core inside show (texture alpha below 255)</summary>
    protected override void DrawModel(Matrix4x4 view, Matrix4x4 projection)
    {
        if (Model == null)
            return;

        Matrix4x4 mvp = Matrix4x4.CreateScale(Scale) * DeathRoll() * Matrix4x4.CreateRotationY(Yaw) *
                        Matrix4x4.CreateTranslation(Position) * view * projection;
        RenderBackend.Current.DrawModelTranslucent(Model, mvp);
    }

    public override void Tick(World world)
    {
        base.Tick(world);
        CurrentAI.Tick(world);
    }

    internal void PlayHopSound() => PlayMobSound("Hop");

    public override void TakeDamage(int amount)
    {
        base.TakeDamage(amount);
        if (IsAlive) return;

        var world = GameContext.Current.GetWorld;
        if (mSize <= 1)
        {
            DropFew(ItemType.Slimeball);
            return;
        }

        int splitCount = GameContext.Current.GameRandom.Next(2, 5);
        for (int i = 0; i < splitCount; i++)
        {
            var offset = new Vector3((float)(GameContext.Current.GameRandom.NextDouble() - 0.5), 0, (float)(GameContext.Current.GameRandom.NextDouble() - 0.5));
            world.AddEntity(new Slime(Position + offset, mSize / 2));
        }
    }

    public static bool IsSlimeChunk(int seed, int chunkX, int chunkZ)
    {
        unchecked
        {
            int h = seed ^ 0x5113E;
            h = h * 31 + chunkX * (int)0x9E3779B1;
            h = h * 31 + chunkZ * (int)0x85EBCA6B;
            h ^= h >> 15;
            h *= (int)0xC2B2AE35;
            h ^= h >> 13;
            return new Random(h).Next(10) == 0;
        }
    }
}