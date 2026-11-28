using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui.Settings;

/// <summary>The preset dropdown: one row per preset under the select, the current one tinted, each with its popup letter.</summary>
internal sealed class PresetListPopover(SettingsWindow window, RECT anchor, Action<string> pick) : ISettingsPopover
{
    public void Paint(Canvas c)
    {
        SettingsTheme t = c.Theme;
        var names = window.Session.Names;
        string current = window.Session.Current;
        var keys = window.Store.ReadPresetKeys();

        int itemHeight = c.S(28), pad = c.S(4), border = c.S(1);
        int height = border * 2 + pad * 2 + names.Count * itemHeight;
        RECT box = new() { Left = anchor.Left, Top = anchor.Bottom + c.S(4), Right = anchor.Right, Bottom = anchor.Bottom + c.S(4) + height };
        c.Block(box);
        c.Box(box, t.P.Panel, t.Border2, c.S(10));

        int y = box.Top + border + pad;
        foreach (string name in names)
        {
            RECT item = new() { Left = box.Left + border + pad, Top = y, Right = box.Right - border - pad, Bottom = y + itemHeight };
            string picked = name;
            bool hover = c.Hit(item, () => pick(picked));
            bool isCurrent = name.Equals(current, StringComparison.OrdinalIgnoreCase);
            if (isCurrent)
                c.Box(item, Gdi.Blend(t.P.Panel, t.P.Accent, 0.14), null, c.S(6));
            else if (hover)
                c.Box(item, Canvas.Hover(t.P.Panel), null, c.S(6));

            int letterWidth = 0;
            if (keys.TryGetValue(name, out char letter))
            {
                letterWidth = c.S(26);
                c.Text(new RECT { Left = item.Right - letterWidth, Top = item.Top, Right = item.Right - c.S(8), Bottom = item.Bottom },
                    letter.ToString(), c.Fonts.Mono, t.Dim, DT_RIGHT);
            }
            c.Text(new RECT { Left = item.Left + c.S(10), Top = item.Top, Right = item.Right - letterWidth, Bottom = item.Bottom },
                name, c.Fonts.Body, isCurrent ? t.P.Accent : t.P.Text, DT_LEFT | DT_END_ELLIPSIS);
            y += itemHeight;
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
