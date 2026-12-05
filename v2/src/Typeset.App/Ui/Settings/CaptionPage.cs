using Typeset.Core.Drawing;
using Typeset.Core.Editing;

namespace Typeset.App.Ui.Settings;

/// <summary>The Caption &amp; Heading page: a Table / Figure / Heading segment over the shared style cards and a caption preview.</summary>
internal sealed class CaptionPage : ISettingsPage
{
    private static readonly string[] Labels = ["Table", "Figure", "Heading"];
    private static readonly string[] Samples =
    [
        "Table 1.1 Sample Observation Results and Spectrophotometer Absorbance Measurements",
        "Figure 2.3 Standard Solution Calibration Curve at 520 nm Wavelength",
        "1.1 Background of the Experiment",
    ];

    private readonly SettingsWindow _w;
    private readonly TextBox _font;
    private readonly PreviewCard _preview = new();
    private readonly StyleRowsOptions[] _options;
    private int _segment;

    public CaptionPage(SettingsWindow window)
    {
        _w = window;
        _font = window.CreateTextBox();
        StyleRows.WireFontBox(_font, Draft, window.Invalidate);
        var list = new FontPopup(window, _font);
        var picker = new ColorPopup(window);
        _options = new StyleRowsOptions[3];
        for (int i = 0; i < 3; i++)
        {
            _options[i] = new StyleRowsOptions
            {
                SecondTitle = "Alignment & Spacing",
                Sizes = i == 2 ? FieldSteps.HeadingSizes : FieldSteps.CaptionSizes,
                SizeFallback = i == 2 ? "12" : "10",
                FontBox = _font,
                FontList = list,
                ColorPicker = picker,
            };
        }
    }

    // Resolved at use time: Save, Revert, Reload and Select replace the drafts.
    private StyleDraft Draft() => _segment switch
    {
        0 => _w.Session.Draft.Table,
        1 => _w.Session.Draft.Figure,
        _ => _w.Session.Draft.Heading,
    };

    /// <summary>The title, the Table / Figure / Heading segment and the live preview stay in view while the cards scroll.</summary>
    public int PaintPinned(Canvas c, int top)
    {
        int y = c.PageTitle(top, "Caption & Heading", "Caption & Heading Styles");
        if (_w.Session.Current == "")
            return y;

        int width = c.SegmentWidth(Labels);
        int segTop = top + (y - top - c.ControlHeight) / 2;
        c.Segment(Canvas.Rect(c.Width - width, segTop, width, c.ControlHeight), Labels, _segment, SelectSegment);

        StyleDraft d = Draft();
        bool heading = _segment == 2;
        string style = d.Use.Contains("style") ? d.Style : heading ? "b" : "none";
        string spacing = d.Use.Contains("spacing") ? d.Spacing : "1.0";
        var look = new PreviewLook(heading ? "Heading Preview" : "Caption Preview", 1.25, style, spacing, false,
            PreviewMetrics.CaptionTextAreaHeight);
        return _preview.Paint(c, y + c.S(12), d, Samples[_segment], look);
    }

    public int Paint(Canvas c, int top)
    {
        if (_w.Session.Current == "")
        {
            _font.Show(false);
            return top;
        }
        int y = StyleRows.Paint(c, top, Draft, _options[_segment], _w.Invalidate);
        return y + c.S(4);
    }

    private void SelectSegment(int index)
    {
        if (index == _segment)
            return;
        _w.ClosePopover();
        _segment = index;
        StyleRows.SyncFontBox(_font, Draft());
    }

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

    public void OnSessionChanged() => StyleRows.SyncFontBox(_font, Draft());

    public void Dispose()
    {
        _preview.Dispose();
        _options[0].FontList.Dispose();
        _options[0].ColorPicker.Dispose();
    }
}
