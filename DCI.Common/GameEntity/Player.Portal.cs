namespace DCI.GameEntity;

public partial class Player
{
    private const float PORTAL_CHARGE_PER_TICK = 0.0125f;
    private const float PORTAL_DRAIN_PER_TICK = 0.05f;
    private const int PORTAL_COOLDOWN_TICKS = 10;
    private const int PORTAL_SPIN_TICKS = 18;
    
    public float TimeInPortal { get; private set; }
    public float PrevTimeInPortal { get; private set; }

    private int mTimeUntilPortal = 20;
    private bool mIsInPortal;
    private int mPortalSpinTicks;

    public void SetInPortal()
    {
        if (mTimeUntilPortal > 0)
            mTimeUntilPortal = PORTAL_COOLDOWN_TICKS;
        else
            mIsInPortal = true;
    }

    public bool TickPortal(out bool started)
    {
        PrevTimeInPortal = TimeInPortal;
        mPortalSpinTicks = (mPortalSpinTicks + 1) % PORTAL_SPIN_TICKS;
        started = false;
        bool full = false;

        if (mIsInPortal)
        {
            started = TimeInPortal == 0f;
            TimeInPortal = MathF.Min(TimeInPortal + PORTAL_CHARGE_PER_TICK, 1f);
            full = TimeInPortal >= 1f;
            mIsInPortal = false;
        }
        else
        {
            TimeInPortal = MathF.Max(TimeInPortal - PORTAL_DRAIN_PER_TICK, 0f);
        }

        if (mTimeUntilPortal > 0)
            mTimeUntilPortal--;

        return full;
    }

    public void OnPortalTravel() => mTimeUntilPortal = PORTAL_COOLDOWN_TICKS;

    public float PortalTimeAt(float partialTick) => PrevTimeInPortal + (TimeInPortal - PrevTimeInPortal) * partialTick;

    private float PortalSpinDegrees(float partialTick) => (mPortalSpinTicks + partialTick) * 20f;
}