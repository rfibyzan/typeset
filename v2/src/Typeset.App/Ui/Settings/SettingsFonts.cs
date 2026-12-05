using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui.Settings;

/// <summary>
/// Every font the Settings window draws with, created for one DPI and freed on <see cref="Dispose"/>. Sizes are the
/// sizes of the zinc design: 13 body, 12 label, 15 card title, 20 page title. Geist ships only Regular and Medium, so nothing asks for a heavier weight (GDI would fake-bold it). UI face Geist, else Segoe UI; mono face JetBrains Mono, else Consolas.
/// </summary>
internal sealed class SettingsFonts : IDisposable
{
    private static string? s_sansFace;
    private static string? s_monoFace;

    private readonly List<nint> _all = [];

    public SettingsFonts(uint dpi)
    {
        Dpi = dpi;
        s_sansFace ??= Fonts.IsInstalled("Geist") ? "Geist" : "Segoe UI";
        s_monoFace ??= Fonts.IsInstalled("JetBrains Mono") ? "JetBrains Mono" : "Consolas";

        PageTitle = Sans(20, FW_MEDIUM);
        CardTitle = Sans(15, FW_MEDIUM);
        Body = Sans(13, FW_NORMAL);
        BodyMedium = Sans(13, FW_MEDIUM);
        Small = Sans(12, FW_NORMAL);
        SmallMedium = Sans(12, FW_MEDIUM);
        SmallMediumItalic = Add(Fonts.FromPixels(ToDevice(12), FW_MEDIUM, s_sansFace, italic: true));
        Mono = MonoFont(11, FW_NORMAL);
        MonoSmall = MonoFont(10, FW_NORMAL);
        SmallUnderline = Add(Fonts.FromPixels(ToDevice(12), FW_NORMAL, s_sansFace, underline: true));
        UpdateTitle = Sans(13, FW_MEDIUM);
    }

    public uint Dpi { get; }

    /// <summary>Page titles, 20 px Medium.</summary>
    public nint PageTitle { get; }
    /// <summary>Card titles, 15 px Medium.</summary>
    public nint CardTitle { get; }
    /// <summary>Inputs, row names, toast and dirty bar text: 13 px.</summary>
    public nint Body { get; }
    public nint BodyMedium { get; }
    /// <summary>Subtitles, notes, buttons: 12 px.</summary>
    public nint Small { get; }
    public nint SmallMedium { get; }
    /// <summary>The Italic button label.</summary>
    public nint SmallMediumItalic { get; }
    /// <summary>Mono 11 px: the preset list letters.</summary>
    public nint Mono { get; }
    /// <summary>Kbd chips and the color picker percent: mono 10 px.</summary>
    public nint MonoSmall { get; }

    /// <summary>The version line's links, 12 px underlined.</summary>
    public nint SmallUnderline { get; }
    /// <summary>The update card title, 13 px Medium.</summary>
    public nint UpdateTitle { get; }

    private nint Sans(double px, int weight) => Add(Fonts.FromPixels(ToDevice(px), weight, s_sansFace!));

    private nint MonoFont(double px, int weight) => Add(Fonts.FromPixels(ToDevice(px), weight, s_monoFace!));

    private int ToDevice(double px) => (int)Math.Round(px * Dpi / 96.0);

    private nint Add(nint font)
    {
        _all.Add(font);
        return font;
    }

    public void Dispose()
    {
        foreach (nint font in _all)
        {
            if (font != 0)
                DeleteObject(font);
        }
        _all.Clear();
    }
}
