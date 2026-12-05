using System.Numerics;

namespace DCI.UI;

internal static class UITheme
{
    public static readonly Vector4 Text = new(0.92f, 0.93f, 0.95f, 1f);
    public static readonly Vector4 TextDim = new(0.64f, 0.67f, 0.74f, 1f);
    public static readonly Vector4 TextMuted = new(0.46f, 0.48f, 0.54f, 1f);

    public static readonly Vector4 Accent = new(0.52f, 0.68f, 0.90f, 1f);
    public static readonly Vector4 AccentBright = new(0.68f, 0.80f, 0.96f, 1f);

    public static readonly Vector4 Panel = new(0.12f, 0.13f, 0.16f, 0.92f);
    public static readonly Vector4 PanelBorder = new(0.42f, 0.45f, 0.52f, 0.70f);

    public static readonly Vector4 Frame = new(0.17f, 0.18f, 0.22f, 1f);
    public static readonly Vector4 FrameHover = new(0.22f, 0.24f, 0.29f, 1f);
    public static readonly Vector4 FrameActive = new(0.26f, 0.30f, 0.38f, 1f);

    public static readonly Vector4 SliderGrab = new(0.62f, 0.65f, 0.72f, 1f);
    public static readonly Vector4 SliderGrabActive = AccentBright;

    public static readonly Vector4 Header = new(0.36f, 0.44f, 0.58f, 0.45f);
    public static readonly Vector4 HeaderHover = new(0.40f, 0.49f, 0.64f, 0.60f);
    public static readonly Vector4 HeaderActive = new(0.45f, 0.55f, 0.72f, 0.75f);

    public static readonly Vector4 Scrollbar = new(0.10f, 0.11f, 0.13f, 1f);
    public static readonly Vector4 ScrollbarGrab = new(0.32f, 0.34f, 0.40f, 1f);
    public static readonly Vector4 ScrollbarHover = new(0.42f, 0.45f, 0.52f, 1f);
    public static readonly Vector4 ScrollbarActive = new(0.52f, 0.56f, 0.64f, 1f);

    public static readonly Vector4 Separator = new(0.45f, 0.48f, 0.55f, 0.40f);

    public static readonly Vector4 RowStripe = new(0.10f, 0.11f, 0.14f, 0.55f);
    public static readonly Vector4 RowSelected = new(0.30f, 0.38f, 0.52f, 0.80f);
}
