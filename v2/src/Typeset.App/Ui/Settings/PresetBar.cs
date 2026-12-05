using Typeset.Core.Editing;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui.Settings;

/// <summary>
/// The .preset-card: a dropdown of presets with New, Rename and Delete; an inline name editor for New and Rename; and
/// the "No presets yet" state. It owns the name EDIT. After every store write it reloads the session and tells the window.
/// </summary>
internal sealed class PresetBar
{
    private readonly SettingsWindow _w;
    private readonly TextBox _name;
    private bool _editing;
    private bool _renaming;
    private bool _focusPending;
    private RECT _select;

    public PresetBar(SettingsWindow window)
    {
        _w = window;
        _name = window.CreateTextBox();
        _name.Enter += Commit;
        _name.Escape += () =>
        {
            if (!_editing)
                return false;
            Cancel();
            return true;
        };
    }

    /// <summary>True when the card shows the taller "No presets yet" block.</summary>
    public bool IsTall => _w.Session.Names.Count == 0 && !_editing;

    private PresetSession Session => _w.Session;

    public void Paint(Canvas c, RECT r)
    {
        c.Card(r);
        if (_editing)
            PaintEditor(c, r);
        else if (Session.Names.Count == 0)
            PaintEmpty(c, r);
        else
            PaintView(c, r);
    }

    /// <summary>Esc with the editor open and the focus elsewhere cancels it.</summary>
    public bool OnKey(int vk)
    {
        if (vk != VK_ESCAPE || !_editing)
            return false;
        Cancel();
        return true;
    }

    private (int Left, int Right, int Top) Inner(Canvas c, RECT r)
    {
        int h = c.ControlHeight;
        return (r.Left + c.S(12), r.Right - c.S(12), r.Top + (r.Bottom - r.Top - h) / 2);
    }

    // ---- view -------------------------------------------------------------------------------------------------

    private void PaintView(Canvas c, RECT r)
    {
        _name.Show(false);
        SettingsTheme t = c.Theme;
        var (left, right, top) = Inner(c, r);
        int h = c.ControlHeight, gap = c.S(8);
        bool missing = Session.CurrentMissing;

        int deleteW = c.ButtonWidth("Delete", style: ButtonStyle.Ghost);
        int renameW = c.ButtonWidth("Rename");
        int newW = c.ButtonWidth("New");
        int x = right - deleteW;
        c.Button(Canvas.Rect(x, top, deleteW, h), "Delete", ButtonStyle.Ghost, AskDelete, missing);
        x -= gap + renameW;
        c.Button(Canvas.Rect(x, top, renameW, h), "Rename", ButtonStyle.Normal, StartRename, missing);
        x -= gap + newW;
        c.Button(Canvas.Rect(x, top, newW, h), "New", ButtonStyle.Normal, StartNew);
        x -= gap;

        // "Preset" label, then the select: 240 px, or less when the window is narrow.
        const string label = "Preset";
        int labelWidth = c.TextWidth(label, c.Fonts.Small);
        c.Text(new RECT { Left = left, Top = top, Right = left + labelWidth, Bottom = top + h }, label, c.Fonts.Small, t.P.Muted);
        left += labelWidth + c.S(10);
        RECT select = Canvas.Rect(left, top, Math.Min(c.S(240), x - left), h);
        _select = c.ToWindow(select);
        bool hover = c.Hit(select, OpenList);
        c.Box(select, hover ? t.MutedFill : t.P.Control, _w.Popover is PresetListPopover ? t.Ring : t.Border2, c.S(6));
        string name = Session.Current;
        int textLeft = select.Left + c.S(10);
        int textRight = select.Right - c.S(26);
        int nameWidth = Math.Min(c.TextWidth(name, c.Fonts.Body), textRight - textLeft);
        c.Text(new RECT { Left = textLeft, Top = select.Top, Right = textLeft + nameWidth, Bottom = select.Bottom },
            name, c.Fonts.Body, t.P.Text, DT_LEFT | DT_END_ELLIPSIS);
        if (missing)
        {
            c.Text(new RECT { Left = textLeft + nameWidth + c.S(5), Top = select.Top, Right = textRight, Bottom = select.Bottom },
                "(removed)", c.Fonts.Body, t.P.Muted, DT_LEFT | DT_END_ELLIPSIS);
        }
        c.Caret(select.Right - c.S(14), (select.Top + select.Bottom) / 2, c.S(4), t.Dim);
    }

    // ---- empty ------------------------------------------------------------------------------------------------

    private void PaintEmpty(Canvas c, RECT r)
    {
        _name.Show(false);
        SettingsTheme t = c.Theme;
        int y = r.Top + c.S(10);
        c.Text(new RECT { Left = r.Left, Top = y, Right = r.Right, Bottom = y + c.S(18) }, "No presets yet", c.Fonts.CardTitle, t.P.Text, DT_CENTER);
        y += c.S(18);
        c.Text(new RECT { Left = r.Left, Top = y, Right = r.Right, Bottom = y + c.S(14) }, "Create your first preset to start formatting.",
            c.Fonts.Small, t.P.Muted, DT_CENTER);
        y += c.S(14) + c.S(8);
        int w = c.ButtonWidth("Create preset", style: ButtonStyle.Primary);
        c.Button(Canvas.Rect(r.Left + (r.Right - r.Left - w) / 2, y, w, c.ControlHeight), "Create preset", ButtonStyle.Primary, StartNew);
    }

    // ---- editor -----------------------------------------------------------------------------------------------

    private void PaintEditor(Canvas c, RECT r)
    {
        var (left, right, top) = Inner(c, r);
        int h = c.ControlHeight, gap = c.S(8);
        int cancelW = c.ButtonWidth("Cancel");
        int saveW = c.ButtonWidth("Save", style: ButtonStyle.Primary);
        int x = right - cancelW;
        c.Button(Canvas.Rect(x, top, cancelW, h), "Cancel", ButtonStyle.Normal, Cancel);
        x -= gap + saveW;
        c.Button(Canvas.Rect(x, top, saveW, h), "Save", ButtonStyle.Primary, Commit);
        x -= gap;

        // A popover over the bar (the unsaved-changes prompt during Rename) must not leave the EDIT showing.
        c.TextField(Canvas.Rect(left, top, x - left, h), _name, disabled: _w.Popover is not null);
        if (_focusPending && _w.Popover is null && IsWindowVisible(_name.Handle) != 0)
        {
            _focusPending = false;
            _name.Focus();
            _name.SelectAll();
        }
    }

    private void StartNew()
    {
        _editing = true;
        _renaming = false;
        _focusPending = true;
        _name.Text = "";
    }

    private void StartRename()
    {
        _editing = true;
        _renaming = true;
        _focusPending = true;
        _name.Text = Session.Current;
    }

    private void Cancel()
    {
        _editing = false;
        _name.Show(false);
        _w.Invalidate();
    }

    private void Commit()
    {
        if (!_editing)
            return;
        string name = _name.Text.Trim();
        if (_renaming)
        {
            string old = Session.Current;
            if (name == old)
            {
                Cancel();
                return;
            }
            string? invalid = PresetNames.Error(name, Session.Names, old);
            if (invalid is not null)
            {
                _w.ShowToast(invalid, ToastKind.Error);
                return;
            }
            // Renaming moves the stored preset, so unsaved edits are saved or dropped first.
            _w.ConfirmUnsaved(() => Rename(old, name));
        }
        else
        {
            Create(name);
        }
    }

    private void Create(string name)
    {
        // The new preset starts as a copy of the open one, or the defaults when there is none.
        PresetDraft from = Session.Names.Count == 0 ? PresetDraft.NewDefault() : Session.Draft.Clone();
        string? error = _w.Store.CreatePreset(name, from);
        if (error is not null)
        {
            _w.ShowToast(error, ToastKind.Error);
            return;
        }
        _editing = false;
        _name.Show(false);
        Session.Revert();
        Session.Reload();
        Session.Select(name);
        _w.NotifySessionChanged();
        _w.ShowToast($"New preset: {name}", ToastKind.Ok);
    }

    private void Rename(string old, string name)
    {
        bool wasActive = Session.Active.Equals(old, StringComparison.OrdinalIgnoreCase);
        string? error = _w.Store.RenamePreset(old, name);
        if (error is not null)
        {
            _w.ShowToast(error, ToastKind.Error);
            return;
        }
        _editing = false;
        _name.Show(false);
        Session.Reload();
        // Only a renamed active preset stays active; renaming another one must not switch the active preset.
        if (wasActive)
            Session.Select(name);
        else
            Session.Show(name);
        _w.NotifySessionChanged();
        _w.ShowToast($"Preset renamed to: {name}", ToastKind.Ok);
    }

    // ---- delete -----------------------------------------------------------------------------------------------

    private void AskDelete()
    {
        string name = Session.Current;
        _w.ShowPopover(new DeletePopover(_w, name, () => Delete(name)));
    }

    private void Delete(string name)
    {
        _w.Store.DeletePreset(name);
        // The deleted preset's unsaved edits go with it.
        Session.Revert();
        Session.Reload();
        _w.NotifySessionChanged();
        _w.ShowToast($"Preset deleted: {name}", ToastKind.Ok);
    }

    // ---- dropdown ---------------------------------------------------------------------------------------------

    private void OpenList()
    {
        if (_w.Popover is PresetListPopover)
        {
            _w.ClosePopover();
            return;
        }
        _w.ShowPopover(new PresetListPopover(_w, _select, Pick));
    }

    private void Pick(string name)
    {
        _w.ClosePopover();
        PresetSession s = Session;
        bool same = name.Equals(s.Current, StringComparison.OrdinalIgnoreCase) && name.Equals(s.Active, StringComparison.OrdinalIgnoreCase);
        switch (s.Select(name))
        {
            case SelectResult.Switched:
                _w.NotifySessionChanged();
                if (!same)
                    _w.ShowToast($"Active preset: {name}", ToastKind.Ok);
                break;
            case SelectResult.NeedsConfirm:
                _w.ConfirmUnsaved(() =>
                {
                    Session.Select(name);
                    _w.NotifySessionChanged();
                    _w.ShowToast($"Active preset: {name}", ToastKind.Ok);
                });
                break;
            default:
                s.Reload();
                _w.NotifySessionChanged();
                break;
        }
    }
}
