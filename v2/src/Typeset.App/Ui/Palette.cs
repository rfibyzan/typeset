namespace Typeset.App.Ui;

/// <summary>Theme colors as 0xRRGGBB. Dark comes from ui/switcher.html :root, light from ui/index.html's light theme.</summary>
internal readonly record struct Palette(
    bool IsDark,
    int Background,
    int Panel,
    int Control,
    int Border,
    int Text,
    int Muted,
    int Subtle,
    int Accent)
{
    public static Palette Dark { get; } = new(
        IsDark: true,
        Background: 0x0B0B0D,
        Panel: 0x17171C,
        Control: 0x111114,
        Border: 0x1E2029,
        Text: 0xF5F5F7,
        Muted: 0xA1A1AA,
        Subtle: 0x63636B,
        Accent: 0x10B981);

    public static Palette Light { get; } = new(
        IsDark: false,
        Background: 0xF1F1F4,
        Panel: 0xFFFFFF,
        Control: 0xF4F4F6,
        Border: 0xE0E0E6,
        Text: 0x1D1D1F,
        Muted: 0x6E6E73,
        Subtle: 0x76767C,
        Accent: 0x0A9B6C);

    public static Palette For(bool dark) => dark ? Dark : Light;

    // The toast is dark in both themes, as in 1.0.17.
    public const int ToastBackground = 0x141416;
    public const int ToastText = 0xFFFFFF;
    public const int ToastOk = 0x10B981;
    public const int ToastError = 0xF87171;
    public const int ToastInfo = 0xA1A1AA;

    /// <summary>0xRRGGBB to a GDI COLORREF (0x00BBGGRR).</summary>
    public static uint ToColorRef(int rgb) => (uint)(((rgb & 0xFF) << 16) | (rgb & 0xFF00) | ((rgb >> 16) & 0xFF));
}
