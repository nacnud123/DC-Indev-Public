using DCI.Core;
using DCI.Terrain;
using DCI.Terrain.Blocks;

namespace DCI.GameEntity.AI;

/// <summary>Swims in strokes: each pull of the tentacles ends in a burst of speed, then it glides to a stop. Heads somewhere new now and then, and keeps to the water.</summary>
public class SwimAi : EntityAi
{
    private const float SWIM_SPEED = 3.5f;
    private const float CLIMB_SPEED = 2f;

    private const float GLIDE_DRAG = 0.9f;

    private const float MIN_PACE = 0.1f;
    private const float MAX_PACE = 0.2f;

    private const float BURST_AT = 0.75f;

    private const float DART_SPEED = 1.6f;

    private const int TURN_CHANCE = 60;

    private const float LOOKAHEAD = 1.5f;
    private const int HEADING_TRIES = 8;

    private const float WATER_PROBE = 0.3f;

    private const int SUFFOCATE_TICKS = TickSystem.TPS;

    private Vector3 mHeading;
    private float mStroke;
    private float mPace;
    private float mSpeed;
    private int mSuffocateTimer;

    public bool IsInWater { get; private set; }

    public SwimAi(Entity entity) : base(entity)
    {
        mPace = RandomPace();
        mStroke = mRandom.NextSingle() * MathF.Tau;
        mHeading = RandomHeading();
    }

    public override void Tick(World world)
    {
        var body = mParentEntity.Position + new Vector3(0f, mParentEntity.Height * 0.5f, 0f);
        IsInWater = IsWater(world, mParentEntity.Position + new Vector3(0f, WATER_PROBE, 0f));

        if (!IsInWater)
        {
            // Stranded: gravity has it, and it can only flop where it lies
            mParentEntity.Velocity = new Vector3(0f, mParentEntity.Velocity.Y, 0f);
            mSpeed = 0f;
            mWasHurt = false;

            if (++mSuffocateTimer >= SUFFOCATE_TICKS)
            {
                mParentEntity.TakeDamage(1);
                mSuffocateTimer = 0;
            }

            return;
        }

        mSuffocateTimer = 0;
        AdvanceStroke();

        if (mWasHurt)
        {
            mWasHurt = false;
            mHeading = PickHeading(world, body);
            mSpeed = DART_SPEED;
            mStroke = MathF.PI;
        }
        else if (mRandom.Next(TURN_CHANCE) == 0 || mParentEntity.HasCollidedHorizontally ||
                 !IsWater(world, body + mHeading * LOOKAHEAD))
        {
            mHeading = PickHeading(world, body);
        }

        var velocity = new Vector3(mHeading.X * SWIM_SPEED, mHeading.Y * CLIMB_SPEED, mHeading.Z * SWIM_SPEED) * mSpeed;

        // Can break the surface, but not swim up out of it
        if (velocity.Y > 0f && !IsWater(world, mParentEntity.Position + new Vector3(0f, mParentEntity.Height, 0f)))
            velocity.Y = 0f;

        mParentEntity.Velocity = velocity;
    }

    private void AdvanceStroke()
    {
        mStroke += mPace;
        if (mStroke >= MathF.Tau)
        {
            mStroke -= MathF.Tau;
            if (mRandom.Next(4) == 0)
                mPace = RandomPace();
        }

        if (mStroke < MathF.PI)
        {
            if (mStroke / MathF.PI > BURST_AT)
                mSpeed = MathF.Max(mSpeed, 1f);
        }
        else
        {
            mSpeed *= GLIDE_DRAG;
        }
    }

    private Vector3 PickHeading(World world, Vector3 from)
    {
        var heading = RandomHeading();
        for (int i = 0; i < HEADING_TRIES && !IsWater(world, from + heading * LOOKAHEAD); i++)
        {
            heading = RandomHeading();
        }

        return heading;
    }

    private Vector3 RandomHeading()
    {
        float angle = mRandom.NextSingle() * MathF.Tau;
        return new Vector3(MathF.Cos(angle), mRandom.NextSingle() - 0.5f, MathF.Sin(angle));
    }

    private float RandomPace() => MIN_PACE + mRandom.NextSingle() * (MAX_PACE - MIN_PACE);

    private static bool IsWater(World world, Vector3 point) => BlockFluid.ContainsPoint(world, BlockType.Water, point);
}
