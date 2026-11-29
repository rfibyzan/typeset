using Typeset.App.Update;
using static Typeset.App.Win32.NativeMethods;
using Typeset.Core.Update;

namespace Typeset.App.Ui.Settings;

/// <summary>
/// The #updateCard at the top of the Settings page. Nothing is painted while <see cref="UpdateService.ShouldShowCard"/>
/// is false. The progress and spinner animate from the clock; the window repaints on its update timer while a
/// download or install runs.
/// </summary>
internal sealed class UpdateCard(SettingsWindow window)
{
    /// <summary>Paints the card at <paramref name="top"/> and returns its bottom, or <paramref name="top"/> when hidden.</summary>
    public int Paint(Canvas c, int top)
    {
        if (window.Updates is not { ShouldShowCard: true, Offer: { } offer } updates)
            return top;

        SettingsTheme t = c.Theme;
        UpdatePhase phase = updates.Phase;
        int bg = t.IsDark ? 0x141113 : 0xFFF5F6;
        int border = Gdi.Blend(bg, 0xF43F5E, 0.35);

        int height = c.S(1) + c.S(8) + c.S(16) + c.S(2) + c.S(14) + c.S(11) + c.S(1);
        RECT card = Canvas.Rect(0, top, c.Width, height);
        c.Block(card);
        c.Box(card, bg, border, c.S(12));

        int left = card.Left + c.S(1) + c.S(18);
        int right = card.Right - c.S(1) - c.S(18);
        int contentTop = card.Top + c.S(1) + c.S(8);
        int contentMid = (card.Top + c.S(1) + c.S(8) + card.Bottom - c.S(1) - c.S(11)) / 2;

        // Buttons, right to left.
        int buttonHeight = c.S(24);
        int buttonTop = contentMid - buttonHeight / 2;
        int x = right;
        string update = "Update to v" + offer.Version;
        switch (phase)
        {
            case UpdatePhase.Available:
            case UpdatePhase.Failed:
                x = Ghost(c, x, buttonTop, buttonHeight, "Later", updates.Later) - c.S(7);
                x = Primary(c, x, buttonTop, buttonHeight, update, updates.Download);
                break;
            case UpdatePhase.Downloading:
                x = Ghost(c, x, buttonTop, buttonHeight, "Cancel", updates.Cancel);
                break;
            default:
                x = Ghost(c, x, buttonTop, buttonHeight, "Installing", () => { }, disabled: true);
                break;
        }
        int textRight = x - c.S(10);

        // Title and version.
        int titleWidth = c.TextWidth("Update Available", c.Fonts.UpdateTitle);
        c.Text(new RECT { Left = left, Top = contentTop, Right = left + titleWidth, Bottom = contentTop + c.S(16) },
            "Update Available", c.Fonts.UpdateTitle, t.P.Text);
        int vx = left + titleWidth + c.S(8);
        PaintVersion(c, vx, contentTop, textRight, updates, offer);

        // Note.
        string note = phase switch
        {
            UpdatePhase.Downloading => "Downloading… you can keep working",
            UpdatePhase.Installing => "Installing… Typeset will close and reopen automatically",
            UpdatePhase.Failed => "Update failed. Try again.",
            _ => offer.Notes,
        };
        int noteTop = contentTop + c.S(16) + c.S(2);
        c.Text(new RECT { Left = left, Top = noteTop, Right = textRight, Bottom = noteTop + c.S(14) },
            note, c.Fonts.Small, t.P.Subtle, DT_LEFT | DT_END_ELLIPSIS);

        if (phase is UpdatePhase.Downloading or UpdatePhase.Installing)
            PaintBar(c, card, updates);
        return card.Bottom;
    }

    private static void PaintVersion(Canvas c, int x, int top, int maxRight, UpdateService updates, UpdateManifest offer)
    {
        SettingsTheme t = c.Theme;
        int rowHeight = c.S(16);
        string versions = $"v{AppVersion.Current} -> v{offer.Version}";
        x = Segment(c, x, top, rowHeight, maxRight, versions, t.P.Muted);
        UpdatePhase phase = updates.Phase;
        if (phase is not (UpdatePhase.Downloading or UpdatePhase.Installing))
            return;
        x = Segment(c, x, top, rowHeight, maxRight, " • ", t.P.Muted);
        if (phase == UpdatePhase.Downloading && updates.Percent >= 0)
        {
            Segment(c, x, top, rowHeight, maxRight, updates.Percent + "%", t.P.Accent);
            return;
        }
        int spin = c.S(10);
        PaintSpinner(c, x, top + (rowHeight - spin) / 2, spin);
        Segment(c, x + spin + c.S(5), top, rowHeight, maxRight, phase == UpdatePhase.Downloading ? "Downloading" : "Installing", t.P.Accent);
    }

    private static int Segment(Canvas c, int x, int top, int height, int maxRight, string text, int color)
    {
        int width = c.TextWidth(text, c.Fonts.Mono);
        if (x >= maxRight)
            return x + width;
        c.Text(new RECT { Left = x, Top = top, Right = Math.Min(x + width, maxRight), Bottom = top + height }, text, c.Fonts.Mono, color);
        return x + width;
    }

    /// <summary>.upd-spin: a 2 px ring in 30% accent with a quarter turn in full accent, one turn every 0.8 s.</summary>
    private static void PaintSpinner(Canvas c, int x, int y, int size)
    {
        SettingsTheme t = c.Theme;
        int bg = t.IsDark ? 0x141113 : 0xFFF5F6;
        int stroke = Math.Max(2, c.S(2));
        c.Ellipse(Canvas.Rect(x + stroke / 2, y + stroke / 2, size - stroke, size - stroke), null,
            Gdi.Blend(bg, t.P.Accent, 0.3), stroke);
        double start = Environment.TickCount64 % 800 / 800.0 * 2 * Math.PI - Math.PI / 2;
        double radius = (size - stroke) / 2.0;
        double cx = x + size / 2.0, cy = y + size / 2.0;
        const int steps = 6;
        for (int i = 0; i < steps; i++)
        {
            double a1 = start + Math.PI / 2 * i / steps, a2 = start + Math.PI / 2 * (i + 1) / steps;
            c.Line((int)Math.Round(cx + Math.Cos(a1) * radius), (int)Math.Round(cy + Math.Sin(a1) * radius),
                (int)Math.Round(cx + Math.Cos(a2) * radius), (int)Math.Round(cy + Math.Sin(a2) * radius), t.P.Accent, stroke);
        }
    }

    /// <summary>#updBar: 3 px along the card's bottom edge. Indeterminate (installing, or percent unknown) is a 40% bar sliding across.</summary>
    private static void PaintBar(Canvas c, RECT card, UpdateService updates)
    {
        SettingsTheme t = c.Theme;
        // The card's corner radius is 12 px; stay clear of the curve instead of clipping to it.
        int inset = c.S(5);
        int barLeft = card.Left + inset, barRight = card.Right - inset;
        int barHeight = c.S(3);
        int barTop = card.Bottom - c.S(1) - barHeight;
        int width = barRight - barLeft;
        c.Fill(new RECT { Left = barLeft, Top = barTop, Right = barRight, Bottom = barTop + barHeight }, t.P.Border);

        int fillLeft, fillRight;
        if (updates.Phase == UpdatePhase.Installing || updates.Percent < 0)
        {
            double phase = Environment.TickCount64 % 1200 / 1200.0;
            // ease-in-out
            double eased = phase < 0.5 ? 2 * phase * phase : 1 - Math.Pow(-2 * phase + 2, 2) / 2;
            int bar = width * 4 / 10;
            int start = (int)Math.Round(-bar + eased * (width + bar));
            fillLeft = Math.Max(0, start);
            fillRight = Math.Min(width, start + bar);
        }
        else
        {
            fillLeft = 0;
            fillRight = width * Math.Clamp(updates.Percent, 0, 100) / 100;
        }
        if (fillRight > fillLeft)
            c.Fill(new RECT { Left = barLeft + fillLeft, Top = barTop, Right = barLeft + fillRight, Bottom = barTop + barHeight }, t.P.Accent);
    }

    /// <summary>A .btn-ghost pill whose right edge is <paramref name="right"/>; returns its left edge.</summary>
    private static int Ghost(Canvas c, int right, int top, int height, string label, Action onClick, bool disabled = false)
    {
        int width = c.ButtonWidth(label, style: ButtonStyle.Ghost) + c.S(4);
        c.Button(Canvas.Rect(right - width, top, width, height), label, ButtonStyle.Ghost, onClick, disabled);
        return right - width;
    }

    /// <summary>The .btn-white pill (always light, dark text). In the light theme it gets a hairline so it shows on the pale card.</summary>
    private static int Primary(Canvas c, int right, int top, int height, string label, Action onClick)
    {
        SettingsTheme t = c.Theme;
        int width = c.S(14) + c.TextWidth(label, c.Fonts.SmallSemibold) + c.S(14) + c.S(2);
        RECT r = Canvas.Rect(right - width, top, width, height);
        bool hover = c.Hit(r, onClick);
        c.Box(r, hover ? 0xFFFFFF : 0xF5F5F7, t.IsDark ? null : t.Border2, height / 2);
        c.Text(r, label, c.Fonts.SmallSemibold, 0x0B0B0D, DT_CENTER);
        return r.Left;
    }

    /// <summary>Opens the release notes page. Only URLs under the project's releases page are opened; failures are ignored.</summary>
    public static void OpenChangelog(UpdateManifest? offer, nint hwnd)
    {
        string url = UpdateEndpoints.ChangelogFor(offer?.Version);
        if (!url.StartsWith(UpdateEndpoints.ChangelogBase, StringComparison.Ordinal))
            return;
        try
        {
            ShellExecuteW(hwnd, "open", url, null, null, SW_SHOW);
        }
        catch (Exception)
        {
        }
    }
}
