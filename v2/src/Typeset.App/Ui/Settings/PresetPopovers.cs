using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui.Settings;

/// <summary>A popover that scrolls with the mouse wheel. <paramref name="delta"/> is the raw WM_MOUSEWHEEL delta (120 per notch, positive = up).</summary>
internal interface IWheelPopover
{
    void OnWheel(int delta);
}

/// <summary>
/// The preset dropdown: one row per preset under the select, the current one tinted, each with its popup letter.
/// At most 10 rows show (fewer when the window ends sooner); the wheel scrolls the rest, and the current preset is
/// scrolled into view on open.
/// </summary>
internal sealed class PresetListPopover(SettingsWindow window, RECT anchor, Action<string> pick) : ISettingsPopover, IWheelPopover
{
    private const int MaxRows = 10;

    private readonly IReadOnlyDictionary<string, char> _keys = window.Store.ReadPresetKeys();
    private int _first;
    private int _maxFirst;
    private bool _placed;

    public void OnWheel(int delta)
    {
        int rows = delta / 120;
        if (rows == 0)
            rows = delta > 0 ? 1 : -1;
        _first = Math.Clamp(_first - rows, 0, _maxFirst);
    }

    public void Paint(Canvas c)
    {
        SettingsTheme t = c.Theme;
        var names = window.Session.Names;
        string current = window.Session.Current;

        int itemHeight = c.S(28), pad = c.S(4), border = c.S(1);
        int top = anchor.Bottom + c.S(4);
        int fit = Math.Max(1, (c.Height - top - c.S(8) - border * 2 - pad * 2) / itemHeight);
        int visible = Math.Min(Math.Min(MaxRows, fit), names.Count);
        _maxFirst = Math.Max(0, names.Count - visible);
        if (!_placed)
        {
            _placed = true;
            for (int i = 0; i < names.Count; i++)
            {
                if (names[i].Equals(current, StringComparison.OrdinalIgnoreCase))
                    _first = Math.Clamp(i - visible / 2, 0, _maxFirst);
            }
        }
        _first = Math.Clamp(_first, 0, _maxFirst);

        int height = border * 2 + pad * 2 + visible * itemHeight;
        RECT box = new() { Left = anchor.Left, Top = top, Right = anchor.Right, Bottom = top + height };
        c.Block(box);
        c.Box(box, t.P.Panel, t.Border2, c.S(10));

        int y = box.Top + border + pad;
        for (int index = _first; index < _first + visible; index++)
        {
            string name = names[index];
            RECT item = new() { Left = box.Left + border + pad, Top = y, Right = box.Right - border - pad - (_maxFirst > 0 ? c.S(6) : 0), Bottom = y + itemHeight };
            string picked = name;
            bool hover = c.Hit(item, () => pick(picked));
            bool isCurrent = name.Equals(current, StringComparison.OrdinalIgnoreCase);
            if (isCurrent)
                c.Box(item, Gdi.Blend(t.P.Panel, t.P.Accent, 0.14), null, c.S(6));
            else if (hover)
                c.Box(item, Canvas.Hover(t.P.Panel), null, c.S(6));

            int letterWidth = 0;
            if (_keys.TryGetValue(name, out char letter))
            {
                letterWidth = c.S(26);
                c.Text(new RECT { Left = item.Right - letterWidth, Top = item.Top, Right = item.Right - c.S(8), Bottom = item.Bottom },
                    letter.ToString(), c.Fonts.Mono, t.Dim, DT_RIGHT);
            }
            c.Text(new RECT { Left = item.Left + c.S(10), Top = item.Top, Right = item.Right - letterWidth, Bottom = item.Bottom },
                name, c.Fonts.Body, isCurrent ? t.P.Accent : t.P.Text, DT_LEFT | DT_END_ELLIPSIS);
            y += itemHeight;
        }
        if (_maxFirst > 0)
        {
            int track = height - border * 2 - pad * 2;
            int thumb = Math.Max(c.S(16), track * visible / names.Count);
            int thumbTop = box.Top + border + pad + (track - thumb) * _first / _maxFirst;
            int left = box.Right - border - c.S(6);
            c.Box(new RECT { Left = left, Top = thumbTop, Right = left + c.S(3), Bottom = thumbTop + thumb }, t.Border2, null, c.S(2));
        }
    }

    public void OnOutsideClick() => window.ClosePopover();

    public void OnEscape() => window.ClosePopover();
}

/// <summary>The #deletePop popover: <c>Delete preset "&lt;n&gt;"?</c> with Cancel and Delete, under the preset bar.</summary>
internal sealed class DeletePopover(SettingsWindow window, string name, Action onDelete) : ISettingsPopover
{
    public void Paint(Canvas c)
    {
        SettingsTheme t = c.Theme;
        RECT bar = window.PresetBarRect(c.Width);
        int pad = c.S(12), buttonHeight = c.ControlHeight, textHeight = c.S(16);
        RECT box = new()
        {
            Left = bar.Left + c.S(10),
            Top = bar.Bottom + c.S(6),
            Right = bar.Right - c.S(10),
            Bottom = bar.Bottom + c.S(6) + c.S(1) + pad + textHeight + c.S(9) + buttonHeight + pad + c.S(1),
        };
        c.Block(box);
        c.Box(box, t.P.Panel, t.Border2, c.S(10));

        int textTop = box.Top + c.S(1) + pad;
        c.Text(new RECT { Left = box.Left + c.S(1) + pad, Top = textTop, Right = box.Right - pad, Bottom = textTop + textHeight },
            $"Delete preset \"{name}\"?", c.Fonts.Body, t.P.Text, DT_LEFT | DT_END_ELLIPSIS);

        int buttonTop = textTop + textHeight + c.S(9);
        int right = box.Right - c.S(1) - pad;
        int deleteW = c.ButtonWidth("Delete", style: ButtonStyle.Danger);
        c.Button(Canvas.Rect(right - deleteW, buttonTop, deleteW, buttonHeight), "Delete", ButtonStyle.Danger, () =>
        {
            window.ClosePopover();
            onDelete();
        });
        int cancelW = c.ButtonWidth("Cancel");
        c.Button(Canvas.Rect(right - deleteW - c.S(7) - cancelW, buttonTop, cancelW, buttonHeight), "Cancel", ButtonStyle.Normal, window.ClosePopover);
    }

    public void OnOutsideClick() => window.ClosePopover();

    public void OnEscape() => window.ClosePopover();
}
