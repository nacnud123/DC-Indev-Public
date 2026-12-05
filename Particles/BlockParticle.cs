namespace DCI.Particles;

/// <summary>A block break debris particle: a billboard showing a random piece of the block's texture</summary>
public struct BlockParticle
{
    public Vector3 Pos;

    public Vector3 Vel;

    public Vector2 UvOffset;

    public Vector2 UvSize;

    public float Size;

    public float Lifetime;

    public float Gravity;

    public Vector3 Tint;
}

/// <summary>A particles.png billboard (smoke, voltite dust, flames, droplets); BlockParticle is the world.png debris kind</summary>
public struct SmokeParticle
{
    public Vector3 Pos;
    public Vector3 Vel;
    public float Size;

    public float Lifetime;

    public float MaxLifetime;

    public float Gravity;

    public Vector3 Color;
    public int Cell;
    public bool IsAnimated;
    public bool HasNoDrift;
    public bool Shrinks;
    public float Drag;
    public bool IsWaterOnly;
    public bool Trails;
    public bool Converges;
    public Vector3 Origin;
}