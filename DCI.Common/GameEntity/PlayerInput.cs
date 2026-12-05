namespace DCI.GameEntity;

/// <summary>One tick's movement intent, filled by the host (keyboard or packets) so Player never reads input devices.</summary>
public struct PlayerInput
{
    public bool IsMovingForward;
    public bool IsMovingBack;
    public bool IsMovingLeft;
    public bool IsMovingRight;

    public bool IsJumpHeld;

    public bool IsJumpPressed;

    public bool IsDescending;

    public bool IsSprinting;

    public bool IsSneaking;

    public bool IsTogglingFly;

    public static readonly PlayerInput None = default;

    public readonly bool HasMovement => IsMovingForward || IsMovingBack || IsMovingLeft || IsMovingRight;
}
