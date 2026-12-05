namespace DCI.Rendering;

/// <summary>Spring damped angle smoothing with a slight overshoot, for the clock and compass wobble.</summary>
public struct AngleSpring
{
    private double mAngle;
    private double mVelocity;

    public double Angle => mAngle;

    public void Step(double target)
    {
        double diff = target - mAngle;
        while (diff < -Math.PI)
        {
            diff += Math.PI * 2.0;
        }
        while (diff >= Math.PI)
        {
            diff -= Math.PI * 2.0;
        }
        diff = Math.Clamp(diff, -1.0, 1.0);

        mVelocity += diff * 0.1;
        mVelocity *= 0.8;
        mAngle += mVelocity;
    }
}
