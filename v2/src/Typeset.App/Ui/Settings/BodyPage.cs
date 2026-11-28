using Typeset.Core;
using Typeset.Core.Editing;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui.Settings;

/// <summary>The Body Text page: the two style cards, the popup letter row and the document preview.</summary>
internal sealed class BodyPage : ISettingsPage
{
    private const string Sample = "Sample Document Format Text: Based on practicum results, the solution changed pH after three consecutive titrations.";

    private readonly SettingsWindow _w;
    private readonly TextBox _font;
    private readonly PreviewCard _preview = new();
    private readonly StyleRowsOptions _options;
    private IReadOnlyDictionary<string, char> _keys = new Dictionary<string, char>();

    public BodyPage(SettingsWindow window)
    {
        _w = window;
        _font = window.CreateTextBox();
        StyleRows.WireFontBox(_font, Draft, window.Invalidate);
        _options = new StyleRowsOptions
        {
            Sizes = FieldSteps.BodySizes,
            SizeFallback = "12",
            FontBox = _font,
            FontList = new FontPopup(window, _font),
            ColorPicker = new ColorPopup(window),
        };
    }

    // Read at use time: Save, Revert, Reload and Select replace the Draft.
    private StyleDraft Draft() => _w.Session.Draft.Body;

    public int Paint(Canvas c, int top)
    {
        int y = c.PageTitle(top, "Body Text", "Paragraph typography for Format Text");
        int gap = c.S(8);
        if (_w.Session.Current == "")
        {
            _font.Show(false);
            return y + gap;
        }
        y = StyleRows.Paint(c, y + gap, Draft, _options, _w.Invalidate);
        y = PaintPopupLetter(c, y + gap);
        y = _preview.Paint(c, y + gap, Draft(), Sample);
        return y + c.S(4);
    }

    /// <summary>The Popup letter card: 14 key caps. The current preset's letter is accent, other presets' letters are dimmed.</summary>
    private int PaintPopupLetter(Canvas c, int top)
    {
        SettingsTheme t = c.Theme;
        PresetSession session = _w.Session;
        int height = c.S(1) + c.S(6) + c.ControlHeight + c.S(6) + c.S(1);
        RECT card = Canvas.Rect(0, top, c.Width, height);
        c.Card(card);

        int mid = top + height / 2;
        int left = card.Left + c.S(14);
        string label = "Popup letter";
        int labelWidth = c.TextWidth(label, c.Fonts.BodyMedium);
        c.Text(new RECT { Left = left, Top = top, Right = left + labelWidth, Bottom = top + height }, label, c.Fonts.BodyMedium, t.P.Text);

        int cap = c.S(24), capGap = c.S(3);
        string order = PresetKeys.Order;
        int capsWidth = order.Length * cap + (order.Length - 1) * capGap;
        int capsLeft = card.Right - c.S(14) - capsWidth;
        int noteLeft = left + labelWidth + c.S(8);
        c.Text(new RECT { Left = noteLeft, Top = top, Right = capsLeft - c.S(10), Bottom = top + height },
            "· pick the preset with this key in the popup", c.Fonts.Small, t.P.Subtle, DT_LEFT | DT_END_ELLIPSIS);

        char mine = _keys.TryGetValue(session.Current, out char m) ? m : '\0';
        var used = new HashSet<char>();
        foreach (var (name, letter) in _keys)
        {
            if (!name.Equals(session.Current, StringComparison.OrdinalIgnoreCase))
                used.Add(letter);
        }

        int x = capsLeft;
        foreach (char letter in order)
        {
            RECT r = Canvas.Rect(x, mid - cap / 2, cap, cap);
            char l = letter;
            bool isMine = letter == mine;
            bool dim = !isMine && used.Contains(letter);
            c.SetDisabled(dim);
            bool hover = c.Hit(r, () => SetLetter(l));
            if (isMine)
            {
                c.Box(r, t.P.Accent, null, c.S(6));
                c.Text(r, letter.ToString(), c.Fonts.MonoSemibold, 0x0B0B0D, DT_CENTER);
            }
            else
            {
                c.Box(r, hover ? Canvas.Hover(t.P.Control) : t.P.Control, hover && !dim ? t.P.Subtle : t.Border2, c.S(6));
                c.Text(r, letter.ToString(), c.Fonts.Mono, hover && !dim ? t.P.Text : t.P.Muted, DT_CENTER);
            }
            c.SetDisabled(false);
            x += cap + capGap;
        }
        return card.Bottom;
    }

    private void SetLetter(char letter)
    {
        string? error = _w.Store.SetPresetKey(_w.Session.Current, letter);
        if (error is not null)
        {
            _w.ShowToast(error, ToastKind.Error);
            return;
        }
        RefreshKeys();
        _w.ShowToast($"Popup letter: {letter}", ToastKind.Ok);
    }

    private void RefreshKeys() => _keys = _w.Store.ResolveAndPersistKeys();

    public bool OnKey(int vk) => false;

    public void OnActivated(bool active)
    {
        if (!active)
        {
            _font.Show(false);
            return;
        }
        OnSessionChanged();
    }

    public void OnSessionChanged()
    {
        RefreshKeys();
        StyleRows.SyncFontBox(_font, Draft());
    }

    public void Dispose()
    {
        _preview.Dispose();
        _options.FontList.Dispose();
        _options.ColorPicker.Dispose();
    }
}
