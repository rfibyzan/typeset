namespace Typeset.App.Ui.Settings;

/// <summary>
/// Settings window colors as 0xRRGGBB, all derived from the zinc tokens in <see cref="Palette"/>
/// (docs/superpowers/specs/2026-12-04-typeset-shadcn-ui-logo-design.md). The property names are the old CSS roles,
/// so pages keep reading the same names.
/// </summary>
internal sealed class SettingsTheme
{
    /// <summary>.row.off .ctl { opacity: 0.35 }.</summary>
    public const double DisabledAlpha = 0.35;

    public required Palette P { get; init; }
    /// <summary>Header and rail. Same as the background in the zinc look; the border separates them.</summary>
    public required int Panel2 { get; init; }
    public required int Border2 { get; init; }
    public required int Dim { get; init; }
    public required int Danger { get; init; }
    public required int Paper { get; init; }
    public required int PaperText { get; init; }
    public required int SwitchOff { get; init; }

    /// <summary>Primary button and the selected popup letter.</summary>
    public required int PrimaryBg { get; init; }
    public required int PrimaryText { get; init; }
    /// <summary>.kbd inside a normal button and inside a primary one.</summary>
    public required int KbdText { get; init; }
    public required int PrimaryKbdText { get; init; }
    public required int PrimaryKbdBorder { get; init; }
    /// <summary>Destructive button hover background.</summary>
    public required int DangerHoverBg { get; init; }
    public required int GhostBg { get; init; }
    public required int GhostBorder { get; init; }
    public required int GhostText { get; init; }

    /// <summary>The header badge, removed in the zinc look (Task 4 deletes these).</summary>
    public required int BadgeBg { get; init; }
    public required int BadgeBorder { get; init; }
    public required int BadgeText { get; init; }
    /// <summary>Window button hovers over the header.</summary>
    public required int WinHover { get; init; }
    public required int CloseHover { get; init; }
    public required int RailActiveBorder { get; init; }

    public required int ToastBg { get; init; }
    public required int ToastText { get; init; }
    public required int ToastBorder { get; init; }
    public required int DirtyBarBg { get; init; }

    /// <summary>"muted": hover wash, segmented track, rail selection.</summary>
    public int MutedFill => P.MutedFill;
    /// <summary>"ring": focus border.</summary>
    public int Ring => P.Ring;

    public bool IsDark => P.IsDark;

    public static SettingsTheme Dark { get; } = From(Palette.Dark);

    public static SettingsTheme Light { get; } = From(Palette.Light);

    public static SettingsTheme For(bool dark) => dark ? Dark : Light;

    private static SettingsTheme From(Palette p) => new()
    {
        P = p,
        Panel2 = p.Background,
        Border2 = p.Border,
        Dim = p.Muted,
        Danger = p.Destructive,
        Paper = 0xFFFFFF,
        PaperText = 0x111114,
        SwitchOff = p.Border,
        PrimaryBg = p.Primary,
        PrimaryText = p.PrimaryText,
        KbdText = p.Muted,
        PrimaryKbdText = p.Muted,
        PrimaryKbdBorder = Gdi.Blend(p.Primary, p.PrimaryText, 0.25),
        DangerHoverBg = Gdi.Blend(p.Background, p.Destructive, 0.10),
        GhostBg = p.Background,
        GhostBorder = p.Background,
        GhostText = p.Text,
        BadgeBg = p.MutedFill,
        BadgeBorder = p.Border,
        BadgeText = p.Text,
        WinHover = p.MutedFill,
        CloseHover = p.Destructive,
        RailActiveBorder = p.MutedFill,
        ToastBg = p.Panel,
        ToastText = p.Text,
        ToastBorder = p.Border,
        DirtyBarBg = p.Panel,
    };
}
