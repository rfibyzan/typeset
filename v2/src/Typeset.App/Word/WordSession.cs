using Typeset.Core;

namespace Typeset.App.Word;

/// <summary>
/// The running Word instance, attached for one action. Dispose it when the action ends so Word is not kept alive.
/// Use it only on the thread that attached.
/// </summary>
internal sealed class WordSession : IDisposable
{
    private readonly Dispatch _app;
    private Dispatch? _selection;
    private RangeTarget? _selectionTarget;

    private WordSession(Dispatch app) => _app = app;

    public static WordSession? TryAttach()
    {
        Dispatch? app = Dispatch.GetActive("Word.Application");
        return app is null ? null : new WordSession(app);
    }

    private Dispatch SelectionObject => _selection ??= _app.GetObject("Selection");

    /// <summary>Selection.Font and Selection.ParagraphFormat, fetched once per session.</summary>
    public IFormatTarget Selection => _selectionTarget ??= new RangeTarget(SelectionObject);

    /// <summary>Selection.ParagraphFormat.OutlineLevel, or 10 (body text) when Word refuses, as 1.0.17 does.</summary>
    public int SelectionOutlineLevel()
    {
        try
        {
            using Dispatch format = SelectionObject.GetObject("ParagraphFormat");
            return Convert.ToInt32(format.Get("OutlineLevel"), System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (Exception)
        {
            return 10;
        }
    }

    /// <summary>
    /// Port of 1.0.17 IsInlineSelection (without the setting check): true when the selection is not empty, lies in one
    /// paragraph and does not cover all of it (the paragraph mark aside). Any Word failure counts as not inline.
    /// </summary>
    public bool IsInlineSelection()
    {
        try
        {
            int start = ToInt(SelectionObject.Get("Start"));
            int end = ToInt(SelectionObject.Get("End"));
            if (start == end)
                return false;
            using Dispatch paragraphs = SelectionObject.GetObject("Paragraphs");
            if (ToInt(paragraphs.Get("Count")) != 1)
                return false;
            using Dispatch paragraph = paragraphs.GetObject("Item", 1);
            using Dispatch range = paragraph.GetObject("Range");
            return start > ToInt(range.Get("Start")) || end < ToInt(range.Get("End")) - 1;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static int ToInt(object? value) => Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Selection.Style = wdStyle (a WdBuiltinStyle id such as -1 Normal, -2 Heading 1).</summary>
    public void SetSelectionStyle(int wdStyle) => SelectionObject.Set("Style", wdStyle);

    /// <summary>
    /// Selection.Paragraphs.Item(i).Range for i = 1..Count. Each yielded target is released when the
    /// enumeration moves on, so use it only inside the loop body.
    /// </summary>
    public IEnumerable<IFormatTarget> SelectionParagraphRanges()
    {
        using Dispatch paragraphs = SelectionObject.GetObject("Paragraphs");
        int count = Convert.ToInt32(paragraphs.Get("Count"), System.Globalization.CultureInfo.InvariantCulture);
        for (int i = 1; i <= count; i++)
        {
            using Dispatch paragraph = paragraphs.GetObject("Item", i);
            using Dispatch range = paragraph.GetObject("Range");
            using RangeTarget target = new(range);
            yield return target;
        }
    }

    /// <summary>
    /// Groups the edits made before disposal into one Word undo entry, as BeginWordUndo/EndWordUndo do in 1.0.17:
    /// no record is started when one is already running, and any failure is ignored.
    /// </summary>
    public IDisposable UndoRecord(string label)
    {
        Dispatch? undo = null;
        try
        {
            undo = _app.GetObject("UndoRecord");
            if (undo.Get("IsRecordingCustomRecord") is false)
            {
                undo.Call("StartCustomRecord", label);
                return new UndoScope(undo);
            }
        }
        catch (Exception)
        {
        }
        undo?.Dispose();
        return NoUndoScope.Instance;
    }

    public void Dispose()
    {
        _selectionTarget?.Dispose();
        _selection?.Dispose();
        _app.Dispose();
    }

    /// <summary>Maps IFormatTarget onto the Font and ParagraphFormat of a Selection or Range, one Set per property.</summary>
    private sealed class RangeTarget : IFormatTarget, IDisposable
    {
        private readonly Dispatch _font;
        private readonly Dispatch _paragraph;

        public RangeTarget(Dispatch owner)
        {
            _font = owner.GetObject("Font");
            try
            {
                _paragraph = owner.GetObject("ParagraphFormat");
            }
            catch
            {
                _font.Dispose();
                throw;
            }
        }

        public string FontName { set => _font.Set("Name", value); }
        public float FontSize { set => _font.Set("Size", value); }
        public bool Bold { set => _font.Set("Bold", value); }
        public bool Italic { set => _font.Set("Italic", value); }
        public int FontColor { set => _font.Set("Color", value); }
        public int Alignment { set => _paragraph.Set("Alignment", value); }
        public float SpaceBefore { set => _paragraph.Set("SpaceBefore", value); }
        public float SpaceAfter { set => _paragraph.Set("SpaceAfter", value); }
        public int LineSpacingRule { set => _paragraph.Set("LineSpacingRule", value); }
        public float LineSpacing { set => _paragraph.Set("LineSpacing", value); }

        public void Dispose()
        {
            _font.Dispose();
            _paragraph.Dispose();
        }
    }

    private sealed class UndoScope(Dispatch undo) : IDisposable
    {
        private Dispatch? _undo = undo;

        public void Dispose()
        {
            Dispatch? undo = _undo;
            _undo = null;
            if (undo is null)
                return;
            try
            {
                undo.Call("EndCustomRecord");
            }
            catch (Exception)
            {
            }
            finally
            {
                undo.Dispose();
            }
        }
    }

    private sealed class NoUndoScope : IDisposable
    {
        public static readonly NoUndoScope Instance = new();

        public void Dispose()
        {
        }
    }
}
