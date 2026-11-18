using Typeset.App.Ui;
using Typeset.App.Word;
using Typeset.Core;

namespace Typeset.App;

/// <summary>
/// The hotkey actions, ported from 1.0.17 ApplyPresetToWord, ApplyCaptionFormat and CycleHeading.
/// Every call re-reads the INI, and the Word session lives only for that call.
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
        if (!IsValid(name, target => FormatApplier.ApplyPreset(target, config)))
            return;

        ApplyToSelection("Typeset: " + name, target => FormatApplier.ApplyPreset(target, config), "Format applied: " + name);
    }

    public void Caption(CaptionKind kind)
    {
        string preset = store.ActivePreset;
        CaptionConfig config = store.GetCaption(preset, kind);
        string source = preset != "" ? preset : (kind == CaptionKind.Table ? "CaptionTabel" : "CaptionGambar");
        if (!IsValid(source, target => FormatApplier.ApplyCaption(target, config, kind)))
            return;

        string label = kind == CaptionKind.Table ? "Table Caption" : "Figure Caption";
        string suffix = preset != "" ? $" ({preset})" : "";
        string undo = "Typeset: Caption " + (kind == CaptionKind.Table ? "tabel" : "gambar");
        ApplyToSelection(undo, target => FormatApplier.ApplyCaption(target, config, kind), label + suffix + " applied");
    }

    public void CycleHeading(int direction)
    {
        try
        {
            using WordSession? word = WordSession.TryAttach();
            if (word is null)
            {
                toast(SelectTextFirst, ToastKind.Error);
                return;
            }

            int level = HeadingCycler.NextLevel(word.SelectionOutlineLevel(), direction);
            string preset = level >= 1 ? store.ActivePreset : "";
            HeadingConfig? heading = preset != "" ? store.GetHeading(preset) : null;
            // Check before the style changes, so a bad value leaves the document untouched.
            if (heading is not null && !IsValid(preset, target => FormatApplier.ApplyHeading(target, heading)))
                return;

            using (word.UndoRecord("Typeset: Heading"))
            {
                word.SetSelectionStyle(HeadingCycler.StyleFor(level));
                if (heading is not null)
                {
                    foreach (IFormatTarget range in word.SelectionParagraphRanges())
                        FormatApplier.ApplyHeading(range, heading);
                }
            }
            toast(level == 0 ? "Style: Normal" : $"Style: Heading {level}", ToastKind.Ok);
        }
        catch (Exception ex)
        {
            toast("Failed: " + ex.Message, ToastKind.Error);
        }
    }

    /// <summary>1.0.17 reports every Word failure here, including no document, as "Select text in Word first."</summary>
    private void ApplyToSelection(string undoLabel, Action<IFormatTarget> apply, string done)
    {
        try
        {
            using WordSession? word = WordSession.TryAttach();
            if (word is null)
            {
                toast(SelectTextFirst, ToastKind.Error);
                return;
            }
            using (word.UndoRecord(undoLabel))
                apply(word.Selection);
            toast(done, ToastKind.Ok);
        }
        catch (Exception)
        {
            toast(SelectTextFirst, ToastKind.Error);
        }
    }

    /// <summary>
    /// FormatApplier validates every number before it writes anything, so a run against a target that ignores
    /// writes checks the config without Word.
    /// </summary>
    private bool IsValid(string preset, Action<IFormatTarget> apply)
    {
        try
        {
            apply(DryRunTarget.Instance);
            return true;
        }
        catch (InvalidPresetValueException ex)
        {
            toast($"Preset '{preset}' has an invalid {ex.Field} value.", ToastKind.Error);
            return false;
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
