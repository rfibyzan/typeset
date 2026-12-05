using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui.Settings;

/// <summary>
/// One page of the Settings window (Body Text, Caption &amp; Heading, Settings). Pages are created when the window is
/// created and disposed when it is destroyed; a page that owns <see cref="TextBox"/>es disposes them in Dispose.
/// </summary>
internal interface ISettingsPage : IDisposable
{
    /// <summary>
    /// Paints the page. The canvas origin is the top-left of the page area, already shifted by the scroll offset, and
    /// output is clipped to the visible viewport; <see cref="Canvas.Width"/> is the page width. <paramref name="top"/>
    /// is the first y to paint at (0 today). Returns the y just below the last thing painted, which is the content
    /// height the window scrolls by. Read <c>window.Session.Draft</c> here every time; never keep a Draft reference.
    /// Place every owned EDIT through <see cref="Canvas.TextField"/> on each paint: the toolkit hides it while a popover
    /// is open, while it is scrolled partly out of view, and while it overlaps the dirty bar or toast. An EDIT the page
    /// does not paint stays wherever it was, so hide it yourself.
    /// </summary>
    int Paint(Canvas c, int top);

    /// <summary>
    /// Paints the part that stays put above the scrolled area (page title, live preview) on a canvas that does not scroll,
    /// and returns the y below it; the scroll viewport starts 12 px under that. The default pins nothing.
    /// </summary>
    int PaintPinned(Canvas c, int top) => top;

    /// <summary>
    /// A key the window did not use itself (WM_KEYDOWN on the window, or an Esc a TextBox did not handle; see
    /// <see cref="TextBox.Escape"/>). Not called while a popover is open. Esc comes here before the
    /// window reverts, so a page closes its own open state (recording, an inline list) first. True when consumed.
    /// </summary>
    bool OnKey(int vk);

    /// <summary>The page became the visible page (true) or another page did (false). Hide owned EDITs on false.</summary>
    void OnActivated(bool active);

    /// <summary>The session's Draft was replaced (activation reload, revert, save, preset switch). Refresh EDIT text from it.</summary>
    void OnSessionChanged();
}

/// <summary>
/// A modal layer drawn over everything (the confirm prompt; later the color palette and font list). The window
/// clears every target recorded before <see cref="Paint"/>, so only the popover's own targets are live, and hides
/// every TextBox when the popover opens (page fields stay hidden until it closes; a popover may show its own field
/// through <see cref="Canvas.TextField"/>).
/// </summary>
internal interface ISettingsPopover
{
    /// <summary>
    /// Paints in window client coordinates (canvas origin 0,0, no clip). Call <see cref="Canvas.Block"/> on the whole
    /// box first, so a click on its background is not an outside click.
    /// </summary>
    void Paint(Canvas c);

    /// <summary>A click that hit none of the popover's targets.</summary>
    void OnOutsideClick();

    /// <summary>Esc while the popover is open. Usually closes it through <see cref="SettingsWindow.ClosePopover"/>.</summary>
    void OnEscape();

    /// <summary>
    /// One page TextBox that stays visible (and keeps its focus) while this popover is open: the field the popover is
    /// anchored to and filters from, such as the font box under the font list. The popover must be drawn clear of the
    /// field's rect; the toolkit keeps every other page TextBox hidden, and shows this one only when it is fully in
    /// view and clear of the dirty bar and toast. A TextBox the popover owns is not declared here; it paints it with
    /// <see cref="Canvas.TextField"/> on the window canvas.
    /// </summary>
    TextBox? AnchorBox => null;

    /// <summary>
    /// The popover was removed: closed, replaced by another one, or the window is being destroyed. Free what it holds
    /// (bitmaps, fonts), hide TextBoxes it owns and release any mouse capture.
    /// </summary>
    void OnClosed() { }
}

/// <summary>
/// A popover that wants the mouse beyond click targets: dragging on a wheel, or picking a pixel. The window captures
/// the mouse while a drag or <see cref="SettingsWindow.BeginPointerCapture"/> is active, so moves and the release
/// arrive even outside the window, and tells the popover if the capture is lost (<see cref="OnPointerCancel"/>).
/// All points are window client coordinates (they may lie outside the window while captured).
/// </summary>
internal interface IPointerPopover : ISettingsPopover
{
    /// <summary>
    /// A press, tested before click targets. Not captured yet: return true to start a drag (the window then captures
    /// the mouse). Already captured (after <see cref="SettingsWindow.BeginPointerCapture"/>): the result is ignored.
    /// </summary>
    bool OnPointerDown(POINT p);

    /// <summary>The mouse moved while captured.</summary>
    void OnPointerMove(POINT p);

    /// <summary>The button was released while captured. The popover ends the capture with <see cref="SettingsWindow.EndPointerCapture"/>.</summary>
    void OnPointerUp(POINT p);

    /// <summary>Another window took the capture (Alt+Tab, a dialog). Drop any drag or pick mode.</summary>
    void OnPointerCancel();

    /// <summary>The cursor to show at <paramref name="p"/>, or 0 for the window's default (hand over targets, arrow elsewhere).</summary>
    nint GetCursor(POINT p);
}

/// <summary>A page that only shows its title and subtitle. Tasks 8 to 11 replace each one.</summary>
internal sealed class PlaceholderPage(string title, string subtitle) : ISettingsPage
{
    public int Paint(Canvas c, int top) => c.PageTitle(top, title, subtitle);

    public bool OnKey(int vk) => false;

    public void OnActivated(bool active) { }

    public void OnSessionChanged() { }

    public void Dispose() { }
}
