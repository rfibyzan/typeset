namespace Typeset.Core.Editing;

public enum SelectResult { Switched, NeedsConfirm, Unknown }

/// <summary>The preset editor's model: which preset is open, its draft, and whether it has unsaved edits.</summary>
public sealed class PresetSession
{
    private readonly TypesetStore _store;
    private PresetDraft _snapshot = new();

    public PresetSession(TypesetStore store)
    {
        _store = store;
        Reload();
    }

    public IReadOnlyList<string> Names { get; private set; } = [];
    public string Current { get; private set; } = "";
    public string Active { get; private set; } = "";
    /// <summary>Edited in place by the UI. Load, Revert and Reload replace this instance, so re-read it after calling them.</summary>
    public PresetDraft Draft { get; private set; } = new();

    /// <summary>True when Current was removed or renamed outside the session while its draft had unsaved edits.</summary>
    public bool CurrentMissing { get; private set; }
    public bool IsDirty => !Draft.SameAs(_snapshot);

    private string? Find(string name) =>
        Names.FirstOrDefault(n => n.Equals(name, StringComparison.OrdinalIgnoreCase));

    private void Load(string name)
    {
        Current = name;
        CurrentMissing = false;
        _snapshot = name == "" ? new PresetDraft() : _store.LoadDraft(name);
        Draft = _snapshot.Clone();
    }

    public void Reload()
    {
        Names = _store.PresetNames();
        Active = _store.ActivePreset;
        var kept = Current == "" ? null : Find(Current);
        if (kept != null)
        {
            Current = kept;
            CurrentMissing = false;
            if (!IsDirty) Load(kept);
            return;
        }
        if (Current != "" && IsDirty)
        {
            CurrentMissing = true;
            return;
        }
        Load(Find(Active) ?? Names.FirstOrDefault() ?? "");
    }

    public SelectResult Select(string name)
    {
        var found = Find(name);
        if (found == null) return SelectResult.Unknown;
        if (found.Equals(Current, StringComparison.OrdinalIgnoreCase))
        {
            if (!found.Equals(Active, StringComparison.OrdinalIgnoreCase))
            {
                _store.Activate(found, DateTime.Now);
                Active = _store.ActivePreset;
            }
            return SelectResult.Switched;
        }
        if (IsDirty)
            return SelectResult.NeedsConfirm;
        Load(found);
        _store.Activate(found, DateTime.Now);
        Active = _store.ActivePreset;
        return SelectResult.Switched;
    }

    /// <summary>Opens a preset in the editor without making it the active one (after renaming a preset that is not active).</summary>
    public void Show(string name)
    {
        var found = Find(name);
        if (found != null) Load(found);
    }

    /// <summary>Writes the draft under Current, re-creating the preset if it was removed or renamed externally, then reloads.</summary>
    public void Save()
    {
        if (Current == "") return;
        _store.SaveDraft(Current, Draft);
        _snapshot = Draft.Clone();
        Reload();
    }

    public void Revert() => Draft = _snapshot.Clone();

    public void ExternalActivate(string name)
    {
        var found = Find(name);
        if (found == null)
        {
            Names = _store.PresetNames();
            found = Find(name);
        }
        Active = found ?? name;
        if (!IsDirty && found != null) Load(found);
    }
}
