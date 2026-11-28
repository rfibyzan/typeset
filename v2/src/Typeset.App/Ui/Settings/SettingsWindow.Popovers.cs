using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui.Settings;

/// <summary>Popover lifecycle, the mouse capture popovers can take (wheel drags, the eyedropper) and the font-name list.</summary>
internal sealed unsafe partial class SettingsWindow
{
    private bool _pointerCapture;
    private IReadOnlyList<string>? _fontNames;

    /// <summary>
    /// The installed font families, sorted. Enumerated on first use and dropped when the window is destroyed, so the
    /// list costs no memory while Settings is closed.
    /// </summary>
    public IReadOnlyList<string> FontNames => _fontNames ??= FontCatalog.Enumerate();

    /// <summary>
    /// Shows a modal popover, closing the one that was open. Every TextBox is hidden first, except the popover's
    /// <see cref="ISettingsPopover.AnchorBox"/>; a popover's own field shows again when the popover paints it. A
    /// minimized window is restored so the prompt can be seen.
    /// </summary>
    public void ShowPopover(ISettingsPopover popover)
    {
        ISettingsPopover? previous = _popover;
        _popover = popover;
        if (previous is not null && !ReferenceEquals(previous, popover))
            previous.OnClosed();
        TextBox? anchor = popover.AnchorBox;
        foreach (TextBox box in _boxes)
        {
            if (box != anchor)
                box.Show(false);
        }
        if (_hwnd != 0)
        {
            if (IsIconic(_hwnd) != 0)
                ShowWindow(_hwnd, SW_RESTORE);
            SetForegroundWindow(_hwnd);
        }
        Invalidate();
    }

    public void ClosePopover()
    {
        ISettingsPopover? popover = _popover;
        _popover = null;
        popover?.OnClosed();
        EndPointerCapture();
        Invalidate();
    }

    /// <summary>
    /// Captures the mouse for the open <see cref="IPointerPopover"/>, so its pointer methods get every move and the
    /// release even outside the window. Always pair it with <see cref="EndPointerCapture"/>; the window also ends it
    /// when the popover closes, the capture is lost, or the window is destroyed.
    /// </summary>
    public void BeginPointerCapture()
    {
        if (_hwnd == 0)
            return;
        _pointerCapture = true;
        SetCapture(_hwnd);
    }

    /// <summary>Releases the capture taken by <see cref="BeginPointerCapture"/>. Safe to call when none is held.</summary>
    public void EndPointerCapture()
    {
        if (!_pointerCapture)
            return;
        // Clear the flag first: ReleaseCapture sends WM_CAPTURECHANGED, which must not read as a lost capture.
        _pointerCapture = false;
        if (_hwnd != 0 && GetCapture() == _hwnd)
            ReleaseCapture();
    }

    /// <summary>A press while a pointer popover is open. True when it was taken (a drag started, or the eyedropper is active).</summary>
    private bool PointerDown(POINT p)
    {
        if (_popover is not IPointerPopover pointer)
            return false;
        if (_pointerCapture)
        {
            pointer.OnPointerDown(p);
            return true;
        }
        if (!pointer.OnPointerDown(p))
            return false;
        BeginPointerCapture();
        return true;
    }

    private bool PointerMove(POINT p)
    {
        if (!_pointerCapture || _popover is not IPointerPopover pointer)
            return false;
        pointer.OnPointerMove(p);
        Invalidate();
        return true;
    }

    private bool PointerUp(POINT p)
    {
        if (!_pointerCapture)
            return false;
        if (_popover is IPointerPopover pointer)
            pointer.OnPointerUp(p);
        EndPointerCapture();
        Invalidate();
        return true;
    }

    private void PointerCaptureLost()
    {
        if (!_pointerCapture)
            return;
        _pointerCapture = false;
        (_popover as IPointerPopover)?.OnPointerCancel();
        Invalidate();
    }

    /// <summary>WM_SETCURSOR: the popover's cursor wins over the hand. True when it set one.</summary>
    private bool SetPopoverCursor()
    {
        if (_popover is not IPointerPopover pointer)
            return false;
        POINT p;
        GetCursorPos(&p);
        ScreenToClient(_hwnd, &p);
        nint cursor = pointer.GetCursor(p);
        if (cursor == 0)
            return false;
        SetCursor(cursor);
        return true;
    }
}
