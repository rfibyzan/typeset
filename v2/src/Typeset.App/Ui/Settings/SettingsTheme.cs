namespace Typeset.App.Ui.Settings;

/// <summary>
/// Settings window colors as 0xRRGGBB, from ui/index.html <c>:root</c> (dark) and <c>body.light</c>. CSS colors with
/// alpha are pre-blended over the surface they sit on.
/// </summary>
internal sealed class SettingsTheme
{
    /// <summary>rgba(127, 127, 140, 0.14): the hover wash over any control.</summary>
    public const int HoverTint = 0x7F7F8C;
    public const double HoverAlpha = 0.14;

    /// <summary>.row.off .ctl { opacity: 0.35 }.</summary>
    public const double DisabledAlpha = 0.35;

    public required Palette P { get; init; }
    public required int Panel2 { get; init; }
    public required int Border2 { get; init; }
    public required int Dim { get; init; }
    public required int Danger { get; init; }
    public required int Paper { get; init; }
    public required int PaperText { get; init; }
    public required int SwitchOff { get; init; }

    /// <summary>.btn-primary and .seg button.active.</summary>
    public required int PrimaryBg { get; init; }
    public required int PrimaryText { get; init; }
    /// <summary>.kbd inside a normal button and inside .btn-primary.</summary>
    public required int KbdText { get; init; }
    public required int PrimaryKbdText { get; init; }
    public required int PrimaryKbdBorder { get; init; }
    /// <summary>.btn-danger:hover background.</summary>
    public required int DangerHoverBg { get; init; }
    public required int GhostBg { get; init; }
    public required int GhostBorder { get; init; }
    public required int GhostText { get; init; }

    /// <summary>.active-badge over the header.</summary>
    public required int BadgeBg { get; init; }
    public required int BadgeBorder { get; init; }
    public required int BadgeText { get; init; }
    /// <summary>.win-btn:hover and .win-btn.close:hover over the header.</summary>
    public required int WinHover { get; init; }
    public required int CloseHover { get; init; }
    /// <summary>.rail-btn.active border, rgba(16, 185, 129, 0.5) over the panel.</summary>
    public required int RailActiveBorder { get; init; }

    public required int ToastBg { get; init; }
    public required int ToastText { get; init; }
    public required int ToastBorder { get; init; }
    public required int DirtyBarBg { get; init; }

    public bool IsDark => P.IsDark;

    public static SettingsTheme Dark { get; } = new()
    {
        P = new Palette(
            IsDark: true,
            Background: 0x0B0B0D,
            Panel: 0x101115,
            Control: 0x111114,
            Border: 0x1E2029,
            Text: 0xF5F5F7,
            Muted: 0xA1A1AA,
            Subtle: 0x8A8A93,
            Accent: 0x10B981),
        Panel2 = 0x0E0E10,
        Border2 = 0x26262E,
        Dim = 0x787B89,
        Danger = 0xF87171,
        Paper = 0xFFFFFF,
        PaperText = 0x111114,
        SwitchOff = 0x3A3A40,
        PrimaryBg = 0xF5F5F7,
        PrimaryText = 0x0B0B0D,
        KbdText = 0xA1A1AA,
        PrimaryKbdText = 0x6E6E73,
        PrimaryKbdBorder = 0xC7C7CC,
        DangerHoverBg = Gdi.Blend(0x111114, 0xF87171, 0.10),
        GhostBg = 0x1E1C20,
        GhostBorder = Gdi.Blend(0x1E1C20, 0xFFFFFF, 0.10),
        GhostText = 0xD4D4D8,
        BadgeBg = Gdi.Blend(0x0E0E10, 0x34D399, 0.12),
        BadgeBorder = Gdi.Blend(0x0E0E10, 0x34D399, 0.35),
        BadgeText = 0x6EE7B7,
        WinHover = Gdi.Blend(0x0E0E10, 0x7F7F8C, 0.18),
        CloseHover = Gdi.Blend(0x0E0E10, 0xF43F5E, 0.85),
        RailActiveBorder = Gdi.Blend(0x101115, 0x10B981, 0.5),
        ToastBg = 0x141416,
        ToastText = 0xF5F5F7,
        ToastBorder = Gdi.Blend(0x141416, 0xFFFFFF, 0.10),
        DirtyBarBg = Gdi.Blend(0x0B0B0D, 0x141418, 0.94),
    };

    public static SettingsTheme Light { get; } = new()
    {
        P = Palette.Light,
        Panel2 = 0xECECF0,
        Border2 = 0xD2D2D8,
        Dim = 0x8E8E93,
        Danger = 0xD70015,
        Paper = 0xFFFFFF,
        PaperText = 0x111114,
        SwitchOff = 0xD2D2D8,
        PrimaryBg = 0x1D1D1F,
        PrimaryText = 0xFFFFFF,
        KbdText = 0x6E6E73,
        PrimaryKbdText = 0xC7C7CC,
        PrimaryKbdBorder = 0x3A3A40,
        DangerHoverBg = Gdi.Blend(0xF4F4F6, 0xF87171, 0.10),
        GhostBg = 0xF4F4F6,
        GhostBorder = 0xD2D2D8,
        GhostText = 0x3F3F46,
        // The CSS has no light badge; #6EE7B7 on the light header is unreadable, so the light accent is used.
        BadgeBg = Gdi.Blend(0xECECF0, 0x0A9B6C, 0.12),
        BadgeBorder = Gdi.Blend(0xECECF0, 0x0A9B6C, 0.35),
        BadgeText = 0x0A7F59,
        WinHover = Gdi.Blend(0xECECF0, 0x7F7F8C, 0.18),
        CloseHover = Gdi.Blend(0xECECF0, 0xF43F5E, 0.85),
        RailActiveBorder = Gdi.Blend(0xFFFFFF, 0x0A9B6C, 0.5),
        ToastBg = 0x1D1D1F,
        ToastText = 0xFFFFFF,
        ToastBorder = Gdi.Blend(0x1D1D1F, 0xFFFFFF, 0.10),
        DirtyBarBg = Gdi.Blend(0xF1F1F4, 0xFFFFFF, 0.96),
    };

    public static SettingsTheme For(bool dark) => dark ? Dark : Light;
}
