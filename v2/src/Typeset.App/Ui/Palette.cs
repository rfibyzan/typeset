namespace Typeset.App.Ui;

/// <summary>
/// Theme colors as 0xRRGGBB: the shadcn zinc tokens from docs/superpowers/specs/2026-12-04-typeset-shadcn-ui-logo-design.md.
/// Background, card and control fill are one color; Accent is the success green, used only for status.
/// </summary>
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
        Background: 0x09090B,
        Panel: 0x09090B,
        Control: 0x09090B,
        Border: 0x27272A,
        Text: 0xFAFAFA,
        Muted: 0xA1A1AA,
        Subtle: 0xA1A1AA,
        Accent: 0x10B981);

    public static Palette Light { get; } = new(
        IsDark: false,
        Background: 0xFFFFFF,
        Panel: 0xFFFFFF,
        Control: 0xFFFFFF,
        Border: 0xE4E4E7,
        Text: 0x09090B,
        Muted: 0x6B6B74,
        Subtle: 0x6B6B74,
        Accent: 0x059669);

    public static Palette For(bool dark) => dark ? Dark : Light;

    /// <summary>"muted": hover wash, segmented track, rail selection.</summary>
    public int MutedFill => IsDark ? 0x27272A : 0xF4F4F5;

    /// <summary>"ring": the focus border.</summary>
    public int Ring => IsDark ? 0x52525B : 0xA1A1AA;

    /// <summary>"primary" and "primary-foreground".</summary>
    public int Primary => IsDark ? 0xFAFAFA : 0x18181B;
    public int PrimaryText => IsDark ? 0x18181B : 0xFAFAFA;

    /// <summary>"destructive".</summary>
    public int Destructive => IsDark ? 0xEF4444 : 0xDC2626;

    // The toast is dark in both themes, as in 1.0.17.
    public const int ToastBackground = 0x141416;
    public const int ToastText = 0xFFFFFF;
    public const int ToastOk = 0x10B981;
    public const int ToastError = 0xF87171;
    public const int ToastInfo = 0xA1A1AA;

    /// <summary>0xRRGGBB to a GDI COLORREF (0x00BBGGRR).</summary>
    public static uint ToColorRef(int rgb) => (uint)(((rgb & 0xFF) << 16) | (rgb & 0xFF00) | ((rgb >> 16) & 0xFF));
}
