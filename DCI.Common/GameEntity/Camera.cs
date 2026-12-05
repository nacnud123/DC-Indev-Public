using DCI.Core;

namespace DCI.GameEntity;

/// <summary>First person camera; bobbing and sprint FOV only change the matrices, never the true eye Position.</summary>
public class Camera
{
    public Vector3 Position;

    public float Pitch { get; private set; }

    public float Yaw { get; private set; } = -90f;

    public float BaseFov = 70f;

    public float Fov { get; private set; } = 70f;

    public bool IsThirdPerson;

    public bool IsFrontView;

    public float ThirdPersonDistance;

    public const float THIRD_PERSON_DISTANCE = 4f;

    public float AspectRatio;
    public float NearPlane = 0.1f;
    public float RenderDistance = 64f;

    public float Sensitivity = 0.1f;
    public bool InvertMouse;

    private const float BOB_MAX_AMOUNT = 0.1f;
    private const float BOB_EASE_PER_TICK = 0.4f;
    private const float FALL_TILT_EASE_PER_TICK = 0.8f;
    private const float BOB_SWAY_SCALE = 0.5f;
    private const float BOB_ROLL_DEGREES = 3.0f;
    private const float BOB_PITCH_DEGREES = 5.0f;

    private float mBobAmount;
    private float mFallTilt;
    private float mWalkDistance;

    public bool UseViewBobbing = true;

    public float SprintFovMult = 1.15f;
    private const float FOV_EASE_PER_SECOND = 8f;

    private float mShakeTimer;
    private float mShakeDuration;
    private const float SHAKE_INTENSITY = 5f;

    private const float HURT_ROLL_DEGREES = 14f;
    
    private float mPortalTime, mPortalSpinDegrees;

    public Camera(Vector3 position, float aspectRatio)
    {
        Position = position;
        AspectRatio = aspectRatio;
    }

    public void Shake(float duration)
    {
        mShakeTimer = duration;
        mShakeDuration = duration;
    }

    public void UpdateShake(float deltaTime)
    {
        if (mShakeTimer > 0f)
            mShakeTimer -= deltaTime;
    }

    /// <summary>Bob phase is driven by walk distance rather than time, so it stays locked to footsteps at any speed</summary>
    public void UpdateBob(float walkDistance, float horizontalSpeed, bool onGround, float deltaTime)
    {
        mWalkDistance = walkDistance;

        float target = onGround ? MathF.Min(horizontalSpeed / TickSystem.TPS, BOB_MAX_AMOUNT) : 0f;

        // Per tick eases raised to dt * TPS, so they approach at the same rate at any frame rate
        float bobEase = 1f - MathF.Pow(1f - BOB_EASE_PER_TICK, deltaTime * TickSystem.TPS);
        float tiltEase = 1f - MathF.Pow(1f - FALL_TILT_EASE_PER_TICK, deltaTime * TickSystem.TPS);

        mBobAmount += (target - mBobAmount) * bobEase;
        mFallTilt += ((onGround ? 0f : 2f) - mFallTilt) * tiltEase;
    }

    public void UpdateFov(bool sprinting, float deltaTime)
    {
        float target = sprinting ? BaseFov * SprintFovMult : BaseFov;
        Fov += (target - Fov) * MathF.Min(1f, FOV_EASE_PER_SECOND * deltaTime);
    }

    public void UpdatePortalWobble(float timeInPortal, float spinDegrees)
    {
        mPortalTime = timeInPortal;
        mPortalSpinDegrees = spinDegrees;
    }

    private Matrix4x4 PortalWobble()
    {
        if (mPortalTime <= 0f)
            return Matrix4x4.Identity;

        float squash = 5f / (mPortalTime * mPortalTime + 5f) - mPortalTime * .04f;
        squash *= squash;
        var axis = Vector3.Normalize(new Vector3(0f, 1f, 1f));
        float spin = float.DegreesToRadians(mPortalSpinDegrees);
        return Matrix4x4.CreateFromAxisAngle(axis, -spin) * Matrix4x4.CreateScale(1f / squash, 1f, 1f) *
               Matrix4x4.CreateFromAxisAngle(axis, spin);
    }

    private float HurtRollRadians()
    {
        if (mShakeTimer <= 0f || mShakeDuration <= 0f)
            return 0f;

        float t = mShakeTimer / mShakeDuration;
        return float.DegreesToRadians(-MathF.Sin(t * t * t * t * MathF.PI) * HURT_ROLL_DEGREES);
    }

    public Vector3 Front
    {
        get
        {
            float yaw = float.DegreesToRadians(Yaw);
            float pitch = float.DegreesToRadians(Pitch);
            return new(
                MathF.Cos(pitch) * MathF.Cos(yaw),
                MathF.Sin(pitch),
                MathF.Cos(pitch) * MathF.Sin(yaw));
        }
    }

    public Vector3 Right => Vector3.Normalize(Vector3.Cross(Front, Vector3.UnitY));

    /// <summary>View bob is applied on the right so the look transform happens first</summary>
    public Matrix4x4 GetViewMatrix()
    {
        bool front = IsThirdPerson && IsFrontView;
        var viewPosition = !IsThirdPerson ? Position : front ? Position + Front * ThirdPersonDistance : Position - Front * ThirdPersonDistance;
        var target = front ? Position : viewPosition + Front;
        var look = Matrix4x4.CreateLookAt(viewPosition, target, Vector3.UnitY) * PortalWobble() *
                   Matrix4x4.CreateRotationZ(HurtRollRadians());
        
        if (!UseViewBobbing || mBobAmount <= 0.0001f)
            return look;

        // Phase scaling puts one full bob cycle at two steps, so the camera dips once per footfall
        float phase = -mWalkDistance * MathF.PI;
        float sway = MathF.Sin(phase) * mBobAmount * BOB_SWAY_SCALE;
        float drop = -MathF.Abs(MathF.Cos(phase) * mBobAmount);

        float roll = float.DegreesToRadians(MathF.Sin(phase) * mBobAmount * BOB_ROLL_DEGREES);
        float nod = float.DegreesToRadians(MathF.Abs(MathF.Cos(phase - 0.2f) * mBobAmount) * BOB_PITCH_DEGREES
                                           + mFallTilt);

        // Applied as nod, roll, then translate, since these are row vector matrices
        var bob = Matrix4x4.CreateRotationX(nod)
                  * Matrix4x4.CreateRotationZ(roll)
                  * Matrix4x4.CreateTranslation(sway, drop, 0f);

        return look * bob;
    }

    /// <summary>Follows RenderDistance (1.5x, at least 150) for depth precision without clipping the sky</summary>
    public float FarPlane => Math.Max(RenderDistance * 1.5f, 150f);

    public Matrix4x4 GetProjectionMatrix()
    {
        return Matrix4x4.CreatePerspectiveFieldOfView(float.DegreesToRadians(Fov), AspectRatio, NearPlane, FarPlane);
    }

    /// <summary>dy is subtracted since screen Y grows downward while pitch grows looking up</summary>
    public void Rotate(float dx, float dy)
    {
        Yaw += dx * Sensitivity;
        Pitch = Math.Clamp(Pitch - dy * Sensitivity * (InvertMouse ? -1f : 1f), -89f, 89f);
    }

    public void SetRotation(float pitch, float yaw)
    {
        Pitch = Math.Clamp(pitch, -89f, 89f);
        Yaw = yaw;
    }
}