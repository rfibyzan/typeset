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
    public PresetDraft Draft { get; private set; } = new();
    public bool IsDirty => !Draft.SameAs(_snapshot);

    private string? Find(string name) =>
        Names.FirstOrDefault(n => n.Equals(name, StringComparison.OrdinalIgnoreCase));

    private void Load(string name)
    {
        Current = name;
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
            if (!IsDirty) Load(kept);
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

    public void Save()
    {
        if (Current == "") return;
        _store.SaveDraft(Current, Draft);
        _snapshot = Draft.Clone();
    }

    public void Revert() => Draft = _snapshot.Clone();

    public void ExternalActivate(string name)
    {
        Active = name;
        var found = Find(name);
        if (!IsDirty && found != null) Load(found);
    }
}
