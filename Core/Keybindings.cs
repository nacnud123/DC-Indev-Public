using Silk.NET.Input;
using SilkKey = Silk.NET.Input.Key;

namespace DCI.Core;

/// <summary>Maps player actions to keys, saved to and loaded from Action=Key lines.</summary>
public static class Keybindings
{
    /// <summary>Abstract, rebindable player actions; game logic branches on these rather than raw keys.</summary>
    public enum Action
    {
        MoveForward,
        MoveBack,
        MoveLeft,
        MoveRight,
        Jump,
        Sprint,
        Sneak,
        ToggleFly,
        Inventory,
        DropItem,
        Wireframe,
        ResetPosition,
        ToggleCursor,
        HideUi,
        CameraScreenshot,
        IsometricMap,
        RenderDistUp,
        RenderDistDown,
        ThirdPerson
    }

    private static readonly Dictionary<Action, SilkKey> Bindings = new()
    {
        [Action.MoveForward] = SilkKey.W,
        [Action.MoveBack] = SilkKey.S,
        [Action.MoveLeft] = SilkKey.A,
        [Action.MoveRight] = SilkKey.D,
        [Action.Jump] = SilkKey.Space,
        [Action.Sprint] = SilkKey.ControlLeft,
        [Action.Sneak] = SilkKey.ShiftLeft,
        [Action.ToggleFly] = SilkKey.F,
        [Action.Inventory] = SilkKey.E,
        [Action.DropItem] = SilkKey.Q,
        [Action.Wireframe] = SilkKey.X,
        [Action.ResetPosition] = SilkKey.R,
        [Action.ToggleCursor] = SilkKey.Tab,
        [Action.HideUi] = SilkKey.F1,
        [Action.CameraScreenshot] = SilkKey.F2,
        [Action.IsometricMap] = SilkKey.F7,
        [Action.RenderDistUp] = SilkKey.Equal,
        [Action.RenderDistDown] = SilkKey.Minus,
        [Action.ThirdPerson] = SilkKey.F5,
    };

    public static SilkKey Get(Action action) => Bindings[action];
    public static void Set(Action action, SilkKey key) => Bindings[action] = key;

    public static SilkKey MoveForward => Get(Action.MoveForward);
    public static SilkKey MoveBack => Get(Action.MoveBack);
    public static SilkKey MoveLeft => Get(Action.MoveLeft);
    public static SilkKey MoveRight => Get(Action.MoveRight);
    public static SilkKey Jump => Get(Action.Jump);
    public static SilkKey Sprint => Get(Action.Sprint);
    public static SilkKey Sneak => Get(Action.Sneak);
    public static SilkKey ToggleFly => Get(Action.ToggleFly);
    public static SilkKey Inventory => Get(Action.Inventory);
    public static SilkKey DropItem => Get(Action.DropItem);
    public static SilkKey Wireframe => Get(Action.Wireframe);
    public static SilkKey ResetPosition => Get(Action.ResetPosition);
    public static SilkKey ToggleCursor => Get(Action.ToggleCursor);
    public static SilkKey HideUi => Get(Action.HideUi);
    public static SilkKey CameraScreenshot => Get(Action.CameraScreenshot);
    public static SilkKey IsometricMap => Get(Action.IsometricMap);
    public static SilkKey RenderDistUp => Get(Action.RenderDistUp);
    public static SilkKey RenderDistDown => Get(Action.RenderDistDown);
    public static SilkKey ThirdPerson => Get(Action.ThirdPerson);

    private const string SAVE_PATH = "keybindings.cfg";

    public static void Save()
    {
        using var w = new StreamWriter(SAVE_PATH);
        foreach (var (action, key) in Bindings)
            w.WriteLine($"{action}={key}");
    }

    public static void Load()
    {
        if (!File.Exists(SAVE_PATH))
            return;

        foreach (var line in File.ReadAllLines(SAVE_PATH))
        {
            var parts = line.Split('=');
            if (parts.Length == 2 && Enum.TryParse<Action>(parts[0], out var action) &&
                Enum.TryParse<SilkKey>(parts[1], out var key))
            {
                Bindings[action] = key;
            }
        }
    }
}
