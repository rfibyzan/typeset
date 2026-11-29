using Typeset.App.Ui;
using Typeset.App.Word;
using Typeset.Core;

namespace Typeset.App;

/// <summary>
/// The hotkey actions, ported from 1.0.17 ApplyPresetToWord, ApplyCaptionFormat and CycleHeading.
/// Every call re-reads the INI, and the Word session lives only for that call. Toasts are shown after the session is
/// released.
/// </summary>
internal sealed class TypesetActions(TypesetStore store, Action<string, ToastKind> toast)
{
    private const string SelectTextFirst = "Select text in Word first.";

    public void FormatText()
    {
        string name = store.ActivePreset;
        if (name == "")
        {
            toast("Create a preset in Typeset first.", ToastKind.Info);
            return;
        }
        string? raw = store.RawPreset(name);
        if (raw is null)
        {
            toast($"Preset '{name}' not found!", ToastKind.Error);
            return;
        }
        PresetConfig? config = PresetConfig.Parse(raw);
        if (config is null)
        {
            toast("Incomplete preset configuration!", ToastKind.Error);
            return;
        }
        if (!IsValid(PresetInvalid(name), target => FormatApplier.ApplyPreset(target, config)))
            return;

        bool smartInline = store.SmartInline;
        bool inline = false;
        bool applied;
        try
        {
            using WordSession? word = WordSession.TryAttach();
            applied = word is not null;
            if (word is not null)
            {
                // 1.0.17 checks after the character format is set; the selection is the same either way.
                inline = smartInline && word.IsInlineSelection();
                using (word.UndoRecord("Typeset: " + name))
                    FormatApplier.ApplyPreset(word.Selection, config, inline);
            }
        }
        catch (Exception)
        {
            applied = false;
        }
        if (!applied)
            toast(SelectTextFirst, ToastKind.Error);
        else
            toast((inline ? "Format applied (inline): " : "Format applied: ") + name, ToastKind.Ok);
    }

    public void Caption(CaptionKind kind)
    {
        string preset = store.ActivePreset;
        CaptionConfig config = store.GetCaption(preset, kind, out CaptionSource source);
        Func<string, string> invalid = source == CaptionSource.Preset
            ? PresetInvalid(preset)
            : field => $"Caption settings ({TypesetStore.LegacyCaptionSection(kind)}) have an invalid {field} value.";
        if (!IsValid(invalid, target => FormatApplier.ApplyCaption(target, config, kind)))
            return;

        string label = kind == CaptionKind.Table ? "Table Caption" : "Figure Caption";
        string suffix = preset != "" ? $" ({preset})" : "";
        string undo = "Typeset: Caption " + (kind == CaptionKind.Table ? "tabel" : "gambar");
        ApplyToSelection(undo, target => FormatApplier.ApplyCaption(target, config, kind), label + suffix + " applied");
    }

    public void CycleHeading(int direction)
    {
        (string Message, ToastKind Kind) result;
        try
        {
            result = CycleHeadingInWord(direction);
        }
        catch (Exception ex)
        {
            result = ("Failed: " + ex.Message, ToastKind.Error);
        }
        toast(result.Message, result.Kind);
    }

    private (string Message, ToastKind Kind) CycleHeadingInWord(int direction)
    {
        using WordSession? word = WordSession.TryAttach();
        if (word is null)
            return (SelectTextFirst, ToastKind.Error);

        int level = HeadingCycler.NextLevel(word.SelectionOutlineLevel(), direction);
        string preset = level >= 1 ? store.ActivePreset : "";
        HeadingConfig? heading = preset != "" ? store.GetHeading(preset) : null;
        // Check before the style changes, so a bad value leaves the document untouched.
        string? invalid = heading is null ? null : Validate(PresetInvalid(preset), target => FormatApplier.ApplyHeading(target, heading));
        if (invalid is not null)
            return (invalid, ToastKind.Error);

        using (word.UndoRecord("Typeset: Heading"))
        {
            word.SetSelectionStyle(HeadingCycler.StyleFor(level));
            if (heading is not null)
            {
                foreach (IFormatTarget range in word.SelectionParagraphRanges())
                    FormatApplier.ApplyHeading(range, heading);
            }
        }
        return (level == 0 ? "Style: Normal" : $"Style: Heading {level}", ToastKind.Ok);
    }

    /// <summary>1.0.17 reports every Word failure here, including no document, as "Select text in Word first."</summary>
    private void ApplyToSelection(string undoLabel, Action<IFormatTarget> apply, string done)
    {
        bool applied;
        try
        {
            applied = ApplyInWord(undoLabel, apply);
        }
        catch (Exception)
        {
            applied = false;
        }
        if (applied)
            toast(done, ToastKind.Ok);
        else
            toast(SelectTextFirst, ToastKind.Error);
    }

    private static bool ApplyInWord(string undoLabel, Action<IFormatTarget> apply)
    {
        using WordSession? word = WordSession.TryAttach();
        if (word is null)
            return false;
        using (word.UndoRecord(undoLabel))
            apply(word.Selection);
        return true;
    }

    private static Func<string, string> PresetInvalid(string preset) =>
        field => $"Preset '{preset}' has an invalid {field} value.";

    private bool IsValid(Func<string, string> describe, Action<IFormatTarget> apply)
    {
        string? invalid = Validate(describe, apply);
        if (invalid is null)
            return true;
        toast(invalid, ToastKind.Error);
        return false;
    }

    /// <summary>
    /// FormatApplier validates every number before it writes anything, so a run against a target that ignores
    /// writes checks the config without Word. Returns the error message, or null when the config is valid.
    /// </summary>
    private static string? Validate(Func<string, string> describe, Action<IFormatTarget> apply)
    {
        try
        {
            apply(DryRunTarget.Instance);
            return null;
        }
        catch (InvalidPresetValueException ex)
        {
            return describe(ex.Field);
        }
    }

    private sealed class DryRunTarget : IFormatTarget
    {
        public static readonly DryRunTarget Instance = new();

        public string FontName { set { } }
        public float FontSize { set { } }
        public bool Bold { set { } }
        public bool Italic { set { } }
        public int FontColor { set { } }
        public int Alignment { set { } }
        public float SpaceBefore { set { } }
        public float SpaceAfter { set { } }
        public int LineSpacingRule { set { } }
        public float LineSpacing { set { } }
    }
}
