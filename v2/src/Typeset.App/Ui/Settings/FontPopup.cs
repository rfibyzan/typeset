using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui.Settings;

/// <summary>
/// The font list (#fontPop): a popover under a font field. It lists the installed fonts that contain the field's text,
/// each row drawn in its own face at 12 px, at most 8 rows with the wheel scrolling the rest. Typing in the field
/// filters and opens it, the combo arrow opens it whole, Up/Down/Enter/Esc work from the field. One instance per page;
/// the page binds the field's rect and its pick action on every paint (<see cref="Bind"/>) so the list always knows
/// where it hangs and what a pick does, even when the user starts by typing.
/// </summary>
internal sealed class FontPopup : ISettingsPopover, IWheelPopover, IDisposable
{
    private const int MaxRows = 8;
    private const int WheelRows = 3;

    private readonly SettingsWindow _w;
    private readonly TextBox _box;
    // Row faces for the rows on screen only. Rows that scroll away are deleted, so at most MaxRows HFONTs exist.
    private readonly Dictionary<string, nint> _faces = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _stale = [];
    private List<string> _items = [];
    private RECT _anchor;
    private Action<string>? _onPick;
    private bool _bound;
    private int _first;
    private int _selected = -1;

    public FontPopup(SettingsWindow window, TextBox box)
    {
        _w = window;
        _box = box;
        box.Changed += OnTyped;
        box.Enter += OnEnter;
        box.Escape += OnBoxEscape;
        box.KeyDown += OnBoxKey;
    }

    public bool IsOpen => ReferenceEquals(_w.Popover, this);

    public TextBox? AnchorBox => _box;

    /// <summary>Tells the list where the field is (window client coordinates) and what picking a name does. Call on every paint of the field.</summary>
    public void Bind(RECT anchor, Action<string> onPick)
    {
        _anchor = anchor;
        _onPick = onPick;
        _bound = true;
    }

    /// <summary>Opens the list under <paramref name="anchor"/> with the names containing <paramref name="filter"/>; empty shows every font.</summary>
    public void Open(RECT anchor, string filter, Action<string> onPick)
    {
        Bind(anchor, onPick);
        Refilter(filter);
        _w.ShowPopover(this);
        _box.Focus();
    }

    public void Close()
    {
        if (IsOpen)
            _w.ClosePopover();
    }

    /// <summary>Rebuilds the visible names. The row matching the field's text exactly is highlighted and scrolled into view.</summary>
    private void Refilter(string filter)
    {
        string query = filter.Trim();
        _items = [];
        foreach (string name in _w.FontNames)
        {
            if (query.Length == 0 || name.Contains(query, StringComparison.OrdinalIgnoreCase))
                _items.Add(name);
        }
        string current = _box.Text.Trim();
        _selected = current.Length == 0 ? -1 : _items.FindIndex(n => n.Equals(current, StringComparison.OrdinalIgnoreCase));
        _first = 0;
        EnsureSelectedVisible();
    }

    private void EnsureSelectedVisible()
    {
        int visible = Math.Min(MaxRows, _items.Count);
        if (_selected >= 0)
        {
            if (_selected < _first)
                _first = _selected;
            else if (_selected >= _first + visible)
                _first = _selected - visible + 1;
        }
        _first = Math.Clamp(_first, 0, Math.Max(0, _items.Count - visible));
    }

    private void Pick(string name)
    {
        Close();
        _onPick?.Invoke(name);
    }

    // ---- keyboard, from the font field --------------------------------------------------------------------------

    private void OnTyped()
    {
        if (!_bound)
            return;
        if (IsOpen)
        {
            Refilter(_box.Text);
            _w.Invalidate();
        }
        else if (_onPick is { } pick)
        {
            Open(_anchor, _box.Text, pick);
        }
    }

    private void OnEnter()
    {
        if (!IsOpen)
            return;
        if (_selected >= 0 && _selected < _items.Count)
            Pick(_items[_selected]);
        else
            Close();
    }

    /// <summary>Esc in the field: closes the list and says so (true); with no list open the window handles it (false).</summary>
    private bool OnBoxEscape()
    {
        if (!IsOpen)
            return false;
        Close();
        return true;
    }

    private bool OnBoxKey(int vk)
    {
        if (vk is not (VK_UP or VK_DOWN))
            return false;
        if (!IsOpen)
        {
            if (_bound && _onPick is { } pick)
                Open(_anchor, "", pick);
            return true;
        }
        int count = _items.Count;
        if (count > 0)
        {
            int step = vk == VK_DOWN ? 1 : -1;
            _selected = _selected < 0 ? (step > 0 ? 0 : count - 1) : (_selected + step + count) % count;
            EnsureSelectedVisible();
        }
        _w.Invalidate();
        return true;
    }

    // ---- popover ------------------------------------------------------------------------------------------------

    public void OnWheel(int delta)
    {
        int rows = delta / 120 * WheelRows;
        if (rows == 0)
            rows = delta > 0 ? 1 : -1;
        _first = Math.Clamp(_first - rows, 0, Math.Max(0, _items.Count - Math.Min(MaxRows, _items.Count)));
    }

    public void OnOutsideClick() => Close();

    public void OnEscape() => Close();

    public void OnClosed()
    {
        FreeFaces();
        _items = [];
        _selected = -1;
    }

    public void Dispose() => FreeFaces();

    public void Paint(Canvas c)
    {
        SettingsTheme t = c.Theme;
        int border = c.S(1), pad = c.S(6), rowHeight = c.S(26), gap = c.S(1);
        int visible = Math.Min(MaxRows, _items.Count);
        int rows = Math.Max(1, visible);
        int height = border * 2 + pad * 2 + rows * rowHeight + (rows - 1) * gap;
        int width = Math.Max(_anchor.Right - _anchor.Left, c.S(190));
        int left = Math.Clamp(_anchor.Left, c.S(8), Math.Max(c.S(8), c.Width - c.S(8) - width));
        int top = _anchor.Bottom + c.S(6);
        if (top + height > c.Height - c.S(8))
            top = _anchor.Top - height - c.S(6) >= c.S(8) ? _anchor.Top - height - c.S(6) : Math.Max(c.S(8), c.Height - height - c.S(8));
        RECT box = new() { Left = left, Top = top, Right = left + width, Bottom = top + height };
        c.Block(box);
        c.Box(box, t.P.Panel, t.Border2, c.S(10));

        int inner = box.Left + border + pad;
        int innerRight = box.Right - border - pad;
        if (_items.Count == 0)
        {
            string raw = _box.Text.Trim();
            string message = raw.Length == 0 ? "No fonts available." : $"No matching font. Press Enter to use \"{raw}\".";
            c.Text(new RECT { Left = inner + c.S(4), Top = box.Top + border + pad, Right = innerRight, Bottom = box.Top + border + pad + rowHeight },
                message, c.Fonts.Small, t.P.Subtle, DT_LEFT | DT_END_ELLIPSIS);
            return;
        }

        _first = Math.Clamp(_first, 0, _items.Count - visible);
        EnsureFaces(c, _first, visible);
        bool scrolls = _items.Count > visible;
        int y = box.Top + border + pad;
        int rowRight = innerRight - (scrolls ? c.S(6) : 0);
        for (int i = _first; i < _first + visible; i++)
        {
            string name = _items[i];
            RECT row = new() { Left = inner, Top = y, Right = rowRight, Bottom = y + rowHeight };
            bool hover = c.Hit(row, () => Pick(name));
            if (i == _selected || hover)
                c.Box(row, Gdi.Blend(t.P.Panel, t.P.Accent, 0.14), null, c.S(6));
            c.Text(new RECT { Left = row.Left + c.S(10), Top = row.Top, Right = row.Right - c.S(10), Bottom = row.Bottom },
                name, _faces.TryGetValue(name, out nint face) ? face : c.Fonts.Body, t.P.Text, DT_LEFT | DT_END_ELLIPSIS);
            y += rowHeight + gap;
        }
        if (scrolls)
        {
            int track = rows * rowHeight + (rows - 1) * gap;
            int thumb = Math.Max(c.S(16), track * visible / _items.Count);
            int thumbTop = box.Top + border + pad + (track - thumb) * _first / (_items.Count - visible);
            int thumbLeft = box.Right - border - c.S(7);
            c.Box(new RECT { Left = thumbLeft, Top = thumbTop, Right = thumbLeft + c.S(3), Bottom = thumbTop + thumb }, t.Border2, null, c.S(2));
        }
    }

    /// <summary>Makes sure the rows on screen have a face and deletes the faces of rows that are not.</summary>
    private void EnsureFaces(Canvas c, int first, int count)
    {
        _stale.Clear();
        foreach (string name in _faces.Keys)
        {
            int index = _items.IndexOf(name);
            if (index < first || index >= first + count)
                _stale.Add(name);
        }
        foreach (string name in _stale)
        {
            DeleteObject(_faces[name]);
            _faces.Remove(name);
        }
        for (int i = first; i < first + count; i++)
        {
            string name = _items[i];
            if (!_faces.ContainsKey(name))
                _faces[name] = Fonts.FromPixels(c.S(12), FW_NORMAL, name);
        }
    }

    private void FreeFaces()
    {
        foreach (nint face in _faces.Values)
            DeleteObject(face);
        _faces.Clear();
    }
}
