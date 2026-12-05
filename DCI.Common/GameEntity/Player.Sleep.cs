using DCI.Terrain;
using DCI.Terrain.Blocks.Interaction;
using DCI.Utils;

namespace DCI.GameEntity;

/// <summary>Lying in a bed: held on the pillow while SleepTicks drives the fade to black.</summary>
public partial class Player
{
    public const int SLEEP_TICKS_TO_SKIP = 100;
    private const float SLEEP_EYE_HEIGHT = 0.3f;
    private const float PILLOW_INSET = 0.25f;
    private const float SLEEP_FEET_DISTANCE = 1.75f;
    private const float SLEEP_VIEW_PITCH = 40f;
    private const float SLEEP_EYE_BACK = 2f;

    public bool IsSleeping { get; private set; }
    public int SleepTicks { get; private set; }
    public bool IsFullyAsleep => IsSleeping && SleepTicks >= SLEEP_TICKS_TO_SKIP;

    private Vector3i mBedHead;
    private Vector3 mBedDir;

    public void StartSleeping(World world, Vector3i bed)
    {
        mBedHead = BlockBed.HeadOf(world, bed);
        var (dx, dz) = BlockBed.FacingOffset(world.GetMetadata(mBedHead));
        mBedDir = new Vector3(dx, 0f, dz);

        IsSleeping = true;
        SleepTicks = 0;
        IsSneaking = false;
        IsSprinting = false;
        Velocity = Vector3.Zero;
        mFallDistance = 0f;

        // After IsSleeping, so the camera uses the sleeping eye height
        Position = SleepingEyeBase();
        AimSleepingCamera();
    }

    public void AimSleepingCamera()
    {
        if (!IsSleeping)
            return;

        float pitch = !Camera.IsThirdPerson ? 0f : Camera.IsFrontView ? SLEEP_VIEW_PITCH : -SLEEP_VIEW_PITCH;
        Camera.SetRotation(pitch, float.RadiansToDegrees(MathF.Atan2(-mBedDir.Z, -mBedDir.X)));
    }

    public void WakeUp(World world)
    {
        if (!IsSleeping)
            return;

        IsSleeping = false;
        SleepTicks = 0;
        Position = BlockBed.ExitPosition(world, mBedHead, mBedDir);
        Camera.SetRotation(0f, Camera.Yaw);
        Velocity = Vector3.Zero;
        mFallDistance = 0f;
    }

    private void ClearSleep()
    {
        IsSleeping = false;
        SleepTicks = 0;
    }

    private Vector3 PillowPosition() =>
        new Vector3(mBedHead.X + 0.5f, mBedHead.Y + BlockBed.MATTRESS_HEIGHT, mBedHead.Z + 0.5f) - mBedDir * PILLOW_INSET;

    private Vector3 SleepingEyeBase() => PillowPosition() + mBedDir * SLEEP_EYE_BACK;

    private Vector3 SleepingFeetPosition() => PillowPosition() + mBedDir * SLEEP_FEET_DISTANCE;

    private void TickSleeping(World world)
    {
        if (world.GetBlock(mBedHead.X, mBedHead.Y, mBedHead.Z) != BlockType.Bed)
        {
            WakeUp(world);
            return;
        }

        base.Position = SleepingEyeBase();
        Velocity = Vector3.Zero;
        mFallDistance = 0f;

        if (SleepTicks < SLEEP_TICKS_TO_SKIP)
            SleepTicks++;
    }
}
