using System.Text;
using Typeset.App.Win32;
using Typeset.Core;
using Typeset.Core.Editing;
using Typeset.Core.Update;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Ui.Settings;

/// <summary>
/// The Settings page: theme, Always on Top, the global shortcut recorder, preset backup, reset and the version line.
/// While a shortcut is being recorded every Typeset hotkey is unregistered (so the old combo can be pressed); every way
/// out of recording goes through <see cref="StopRecording"/>, which registers them again.
/// </summary>
internal sealed class AppSettingsPage : ISettingsPage
{
    private const string Filter = "JSON (*.json)";

    private static readonly string[] ThemeLabels = ["Light", "Dark"];

    private static readonly (ShortcutId Id, string Label)[] Rows =
    [
        (ShortcutId.Format, "Format Text"),
        (ShortcutId.Switcher, "Select Preset"),
        (ShortcutId.CapTable, "Table Caption"),
        (ShortcutId.CapFig, "Figure Caption"),
        (ShortcutId.Heading, "Heading Cycler"),
        (ShortcutId.Menu, "Typeset Menu"),
    ];

    private readonly SettingsWindow _w;
    private readonly string[] _combos = new string[Rows.Length];
    private int _recording = -1;
    private RECT _resetCard;
    private readonly UpdateCard _updateCard;

    public AppSettingsPage(SettingsWindow window)
    {
        _w = window;
        _updateCard = new UpdateCard(window);
        RefreshCombos();
    }

    private TypesetStore Store => _w.Store;

    private void RefreshCombos()
    {
        for (int i = 0; i < Rows.Length; i++)
        {
            string combo = Store.GetShortcut(Rows[i].Id);
            _combos[i] = Rows[i].Id == ShortcutId.Heading ? combo + "+Arrow" : combo;
        }
    }

    // ---- paint ------------------------------------------------------------------------------------------------

    public int Paint(Canvas c, int top)
    {
        // A popover (the unsaved prompt, the preset popovers) ends recording: the keys would not reach the page anyway.
        if (_recording >= 0 && _w.Popover is not null)
            StopRecording();

        int y = c.PageTitle(top, "Settings", "Shortcuts and app info.");
        int lineHeight = c.S(16);
        PaintVersionLine(c, y + c.S(6), lineHeight);
        y += c.S(6) + lineHeight + c.S(12);

        int gap = c.S(12);
        int cardBottom = _updateCard.Paint(c, y);
        if (cardBottom > y)
            y = cardBottom + gap;
        y = PaintAppearance(c, y) + gap;
        y = PaintShortcuts(c, y) + gap;
        y = PaintBackup(c, y) + gap;
        y = PaintReset(c, y);
        return y + c.S(4);
    }

    /// <summary>The version line under the subtitle: <c>Typeset v&lt;ver&gt; · View Changelog · Check for updates</c>, the links underlined.</summary>
    private void PaintVersionLine(Canvas c, int top, int height)
    {
        SettingsTheme t = c.Theme;
        nint plain = c.Fonts.Small;
        string head = $"Typeset v{AppVersion.Current}";
        const string sep = "  ·  ", changelog = "View Changelog", check = "Check for updates";
        int x = 0;
        int headWidth = c.TextWidth(head, plain), sepWidth = c.TextWidth(sep, plain);
        c.Text(new RECT { Left = x, Top = top, Right = x + headWidth, Bottom = top + height }, head, plain, t.P.Muted);
        x += headWidth;
        c.Text(new RECT { Left = x, Top = top, Right = x + sepWidth, Bottom = top + height }, sep, plain, t.P.Muted);
        x = VersionLink(c, x + sepWidth, top, height, changelog, () => UpdateCard.OpenChangelog(_w.Updates?.Offer, _w.Hwnd));
        c.Text(new RECT { Left = x, Top = top, Right = x + sepWidth, Bottom = top + height }, sep, plain, t.P.Muted);
        VersionLink(c, x + sepWidth, top, height, check, () => _w.Updates?.CheckNow(true));
    }

    private static int VersionLink(Canvas c, int x, int top, int height, string text, Action onClick)
    {
        RECT r = new() { Left = x, Top = top, Right = x + c.TextWidth(text, c.Fonts.SmallUnderline), Bottom = top + height };
        bool hover = c.Hit(r, onClick);
        c.Text(r, text, c.Fonts.SmallUnderline, hover ? c.Theme.P.Muted : c.Theme.P.Text);
        return r.Right;
    }

    private static int RowHeight(Canvas c) => c.S(StyleRows.RowHeight);

    /// <summary>A card with a title and <paramref name="rows"/> rows of <see cref="RowHeight"/>, divided by 1 px lines, and an optional description under the title.</summary>
    private static RECT CardFor(Canvas c, int top, int rows, bool description = false) =>
        Canvas.Rect(0, top, c.Width, c.CardPad + c.S(20) + (description ? c.S(18) : 0) + c.S(12)
            + rows * RowHeight(c) + (rows - 1) * Math.Max(1, c.S(1)) + c.CardPad - c.S(6));

    /// <summary>Draws the divider above a row after the first; returns the row's top.</summary>
    private static int NextRow(Canvas c, RECT card, int y, int index)
    {
        if (index == 0)
            return y;
        c.Divider(card.Left + c.CardPad, card.Right - c.CardPad, y);
        return y + Math.Max(1, c.S(1));
    }

    private static void RowLabel(Canvas c, RECT card, int rowTop, int rowHeight, string text) =>
        c.Text(new RECT { Left = card.Left + c.CardPad, Top = rowTop, Right = card.Right - c.CardPad, Bottom = rowTop + rowHeight },
            text, c.Fonts.Body, c.Theme.P.Text);

    /// <summary>Appearance: Theme, Always on Top and Smart Inline Format, each control on the right.</summary>
    private int PaintAppearance(Canvas c, int top)
    {
        int rowHeight = RowHeight(c);
        RECT card = CardFor(c, top, 3);
        c.Card(card);
        int y = c.CardHeading(card, "Appearance");
        int right = card.Right - c.CardPad;
        int CtlTop(int rowTop) => rowTop + (rowHeight - c.ControlHeight) / 2;

        y = NextRow(c, card, y, 0);
        RowLabel(c, card, y, rowHeight, "Theme");
        int width = c.SegmentWidth(ThemeLabels);
        c.Segment(Canvas.Rect(right - width, CtlTop(y), width, c.ControlHeight), ThemeLabels, Store.IsDarkTheme ? 1 : 0, SetTheme);
        y += rowHeight;

        y = NextRow(c, card, y, 1);
        RowLabel(c, card, y, rowHeight, "Always on Top");
        bool on = Store.AlwaysOnTop;
        c.Switch(Canvas.Rect(right - c.SwitchWidth, y, c.SwitchWidth, rowHeight), on, () => SetAlwaysOnTop(!on));
        y += rowHeight;

        y = NextRow(c, card, y, 2);
        // As in 1.0.17: a partial selection gets font, size, style and color only.
        RowLabel(c, card, y, rowHeight, "Smart Inline Format");
        int nameWidth = c.TextWidth("Smart Inline Format", c.Fonts.Body);
        int noteLeft = card.Left + c.CardPad + nameWidth + c.S(10);
        c.Text(new RECT { Left = noteLeft, Top = y, Right = right - c.SwitchWidth - c.S(12), Bottom = y + rowHeight },
            "Partial selection keeps paragraph spacing", c.Fonts.Small, c.Theme.P.Muted, DT_LEFT | DT_END_ELLIPSIS);
        bool inline = Store.SmartInline;
        c.Switch(Canvas.Rect(right - c.SwitchWidth, y, c.SwitchWidth, rowHeight), inline, () => SetSmartInline(!inline));
        return card.Bottom;
    }

    /// <summary>The card's description line under its title; returns the y of the first row.</summary>
    private static int Description(Canvas c, RECT card, string text)
    {
        int top = card.Top + c.CardPad + c.S(20) + c.S(2);
        c.Text(new RECT { Left = card.Left + c.CardPad, Top = top, Right = card.Right - c.CardPad, Bottom = top + c.S(16) },
            text, c.Fonts.Small, c.Theme.P.Muted, DT_LEFT | DT_END_ELLIPSIS);
        return card.Top + c.CardPad + c.S(20) + c.S(18) + c.S(12);
    }

    private int PaintShortcuts(Canvas c, int top)
    {
        SettingsTheme t = c.Theme;
        int rowHeight = RowHeight(c);
        RECT card = CardFor(c, top, Rows.Length, description: true);
        c.Card(card);
        c.CardHeading(card, "Global Keyboard Shortcuts");
        int y = Description(c, card, _recording >= 0
            ? "Combos used by other apps can't be captured. Esc cancels."
            : "Click Edit, then press a new shortcut. Shortcuts already in use will be rejected with a warning.");

        int right = card.Right - c.CardPad;
        int editWidth = c.ButtonWidth("Edit", style: ButtonStyle.Ghost);
        for (int i = 0; i < Rows.Length; i++)
        {
            y = NextRow(c, card, y, i);
            int row = i;
            bool recording = _recording == i;
            RowLabel(c, card, y, rowHeight, Rows[i].Label);

            int ctlTop = y + (rowHeight - c.ControlHeight) / 2;
            c.Button(Canvas.Rect(right - editWidth, ctlTop, editWidth, c.ControlHeight), "Edit", ButtonStyle.Ghost, () => StartRecording(row));

            int chipRight = right - editWidth - c.S(8);
            string combo = recording ? "Press a new shortcut…" : _combos[i];
            nint font = c.Fonts.Small;
            int chipWidth = c.TextWidth(combo, font) + c.S(12);
            int chipHeight = c.S(20);
            RECT chip = Canvas.Rect(chipRight - chipWidth, y + (rowHeight - chipHeight) / 2, chipWidth, chipHeight);
            int ink = t.P.Muted;
            if (recording)
            {
                double phase = Environment.TickCount64 % 1000 / 1000.0;
                ink = Gdi.Blend(t.P.Panel, t.P.Text, 0.45 + 0.55 * Math.Abs(2 * phase - 1));
            }
            c.Box(chip, recording ? t.MutedFill : t.P.Panel, recording ? t.Ring : t.Border2, c.S(4));
            c.Text(chip, combo, font, ink, DT_CENTER);
            y += rowHeight;
        }
        return card.Bottom;
    }

    private int PaintBackup(Canvas c, int top)
    {
        int rowHeight = RowHeight(c);
        RECT card = CardFor(c, top, 1, description: true);
        c.Card(card);
        c.CardHeading(card, "Preset Backup");
        int y = Description(c, card, "Save presets to JSON (a cloud drive syncs PCs). Import merges the file here.");

        RowLabel(c, card, y, rowHeight, "Presets file");
        int ctlTop = y + (rowHeight - c.ControlHeight) / 2;
        int importWidth = c.ButtonWidth("Import");
        int exportWidth = c.ButtonWidth("Export");
        int x = card.Right - c.CardPad - importWidth;
        c.Button(Canvas.Rect(x, ctlTop, importWidth, c.ControlHeight), "Import", ButtonStyle.Normal, ImportPresets);
        x -= c.S(8) + exportWidth;
        c.Button(Canvas.Rect(x, ctlTop, exportWidth, c.ControlHeight), "Export", ButtonStyle.Normal, ExportPresets);
        return card.Bottom;
    }

    private int PaintReset(Canvas c, int top)
    {
        SettingsTheme t = c.Theme;
        int height = c.CardPad + c.S(20) + c.S(18) + c.CardPad;
        RECT card = Canvas.Rect(0, top, c.Width, height);
        c.Card(card);
        _resetCard = c.ToWindow(card);

        int textLeft = card.Left + c.CardPad;
        int nameTop = top + c.CardPad;
        c.Text(new RECT { Left = textLeft, Top = nameTop, Right = card.Right - c.S(120), Bottom = nameTop + c.S(20) },
            "Reset", c.Fonts.CardTitle, t.P.Text);
        c.Text(new RECT { Left = textLeft, Top = nameTop + c.S(22), Right = card.Right - c.S(120), Bottom = nameTop + c.S(38) },
            "Restore all presets and settings to defaults", c.Fonts.Small, t.P.Muted, DT_LEFT | DT_END_ELLIPSIS);

        int width = c.ButtonWidth("Reset", style: ButtonStyle.Danger);
        int ctlTop = top + (height - c.ControlHeight) / 2;
        c.Button(Canvas.Rect(card.Right - c.CardPad - width, ctlTop, width, c.ControlHeight), "Reset", ButtonStyle.Danger, AskReset);
        return card.Bottom;
    }

    // ---- theme, always on top ---------------------------------------------------------------------------------

    private void SetTheme(int index)
    {
        Store.SetTheme(index == 1);
        _w.ApplyAppearance();
    }

    private void SetAlwaysOnTop(bool on)
    {
        Store.SetAlwaysOnTop(on);
        _w.ApplyAppearance();
    }

    private void SetSmartInline(bool on)
    {
        Store.SetSmartInline(on);
        _w.Invalidate();
    }

    // ---- shortcut recording -----------------------------------------------------------------------------------

    private void StartRecording(int row)
    {
        _w.ClosePopover();
        bool first = _recording < 0;
        _recording = row;
        if (first)
        {
            _w.Hotkeys.UnregisterAll();
            _w.KeyCapture = OnCaptureKey;
            _w.CaptureLost = () => StopRecording();
            _w.SetPulse(true);
        }
        _w.Invalidate();
    }

    /// <summary>Ends recording and registers every hotkey again. A no-op when not recording, so each exit path may call it.</summary>
    private void StopRecording()
    {
        if (_recording < 0)
            return;
        _recording = -1;
        _w.KeyCapture = null;
        _w.CaptureLost = null;
        _w.SetPulse(false);
        try
        {
            IReadOnlyList<string> failed = _w.Hotkeys.RegisterAll(Store);
            if (failed.Count > 0)
                _w.ShowToast($"Shortcuts in use: {string.Join(", ", failed)}", ToastKind.Error);
        }
        catch (Exception)
        {
            _w.ShowToast("Failed to restore shortcuts", ToastKind.Error);
        }
        finally
        {
            _w.Invalidate();
        }
    }

    private static bool IsDown(int vk) => GetKeyState(vk) < 0;

    private bool OnCaptureKey(int vk)
    {
        uint mods = 0;
        if (IsDown(VK_MENU))
            mods |= 1;
        if (IsDown(VK_CONTROL))
            mods |= 2;
        if (IsDown(VK_SHIFT))
            mods |= 4;
        if (IsDown(VK_LWIN) || IsDown(VK_RWIN))
            mods |= 8;
        // Alt+F4 cancels the recording; it is never registered, and returning true keeps the window open.
        if (vk == VK_F4 && (mods & 1) != 0)
        {
            StopRecording();
            return true;
        }
        if (vk == VK_ESCAPE && mods == 0)
        {
            StopRecording();
            return true;
        }

        ShortcutId id = Rows[_recording].Id;
        CaptureResult result = ShortcutCapture.FromKey(mods, (uint)vk, id == ShortcutId.Heading);
        if (result.IsPending)
            return true;
        if (result.Error is { } error)
        {
            _w.ShowToast(error, ToastKind.Info);
            return true;
        }

        string display = result.Display!;
        StopRecording();
        if (Store.CheckShortcut(id, display) is { } clash)
        {
            _w.ShowToast(clash, ToastKind.Error);
            return true;
        }
        string oldDisplay = Store.GetShortcut(id);
        if (!_w.Hotkeys.TryRebind(id, display))
        {
            _w.ShowToast("Failed to bind shortcut", ToastKind.Error);
            return true;
        }
        try
        {
            Store.SetShortcut(id, display);
        }
        catch (Exception)
        {
            _w.Hotkeys.TryRebind(id, oldDisplay);
            _w.ShowToast("Failed to bind shortcut", ToastKind.Error);
            return true;
        }
        RefreshCombos();
        _w.ShowToast("Shortcut updated", ToastKind.Ok);
        return true;
    }

    // ---- backup and reset -------------------------------------------------------------------------------------

    private void ExportPresets()
    {
        StopRecording();
        string? path = FileDialogs.Save(_w.Hwnd, "Typeset-presets.json", Filter);
        if (path is null)
            return;
        try
        {
            string json = PresetBackup.Export(Store, DateTime.Now);
            File.WriteAllText(path, json, new UTF8Encoding(false));
            _w.ShowToast($"Exported {Store.PresetNames().Count()} preset(s).", ToastKind.Ok);
        }
        catch (Exception)
        {
            _w.ShowToast("Export failed.", ToastKind.Error);
        }
    }

    private void ImportPresets()
    {
        StopRecording();
        _w.ConfirmUnsaved(ImportFromFile);
    }

    private void ImportFromFile()
    {
        string? path = FileDialogs.Open(_w.Hwnd, Filter);
        if (path is null)
            return;
        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception)
        {
            _w.ShowToast("Import failed: cannot read file.", ToastKind.Error);
            return;
        }
        if (PresetBackup.Import(Store, json) is not { } result)
        {
            _w.ShowToast("Import failed: not a Typeset backup.", ToastKind.Error);
            return;
        }
        _w.Session.Reload();
        _w.NotifySessionChanged();
        string text = $"Imported {result.Imported} preset(s)"
            + (result.Renamed > 0 ? $", {result.Renamed} renamed" : "")
            + (result.Skipped > 0 ? $", {result.Skipped} skipped" : "") + ".";
        _w.ShowToast(text, ToastKind.Ok);
    }

    private void AskReset()
    {
        StopRecording();
        _w.ShowPopover(new ResetPopover(this));
    }

    private void DoReset()
    {
        Store.Reset();
        IReadOnlyList<string> failed = _w.Hotkeys.RegisterAll(Store);
        _w.Session.Reload();
        RefreshCombos();
        _w.ApplyAppearance();
        _w.NotifySessionChanged();
        if (failed.Count > 0)
            _w.ShowToast($"Settings reset. Shortcuts in use: {string.Join(", ", failed)}. Close Typeset AHK, then restart Typeset.", ToastKind.Error);
        else
            _w.ShowToast("Settings reset", ToastKind.Ok);
    }

    /// <summary>"Discard all changes and restore defaults?" under the reset card.</summary>
    private sealed class ResetPopover(AppSettingsPage page) : ISettingsPopover
    {
        public void Paint(Canvas c)
        {
            SettingsTheme t = c.Theme;
            SettingsWindow w = page._w;
            int pad = c.S(12);
            int textHeight = c.S(16);
            int boxHeight = c.S(1) + pad + textHeight + c.S(9) + c.ControlHeight + pad + c.S(1);
            RECT card = page._resetCard;
            int boxTop = card.Bottom + c.S(6);
            if (boxTop + boxHeight > c.Height)
                boxTop = card.Top - c.S(6) - boxHeight;
            RECT box = Canvas.Rect(card.Left + c.S(10), boxTop, card.Right - card.Left - c.S(20), boxHeight);
            c.Block(box);
            c.Box(box, t.P.Panel, t.Border2, c.S(10));

            int textTop = box.Top + c.S(1) + pad;
            c.Text(new RECT { Left = box.Left + c.S(1) + pad, Top = textTop, Right = box.Right - pad, Bottom = textTop + textHeight },
                "Discard all changes and restore defaults?", c.Fonts.Body, t.P.Text, DT_LEFT | DT_END_ELLIPSIS);

            int buttonTop = textTop + textHeight + c.S(9);
            int resetWidth = c.ButtonWidth("Reset", style: ButtonStyle.Danger);
            int x = box.Right - c.S(1) - pad - resetWidth;
            c.Button(Canvas.Rect(x, buttonTop, resetWidth, c.ControlHeight), "Reset", ButtonStyle.Danger, () =>
            {
                w.ClosePopover();
                w.ConfirmUnsaved(page.DoReset);
            });
            int cancelWidth = c.ButtonWidth("Cancel");
            c.Button(Canvas.Rect(x - c.S(7) - cancelWidth, buttonTop, cancelWidth, c.ControlHeight), "Cancel", ButtonStyle.Normal, w.ClosePopover);
        }

        public void OnOutsideClick() => page._w.ClosePopover();

        public void OnEscape() => page._w.ClosePopover();
    }

    // ---- page interface ---------------------------------------------------------------------------------------

    public bool OnKey(int vk) => false;

    public void OnActivated(bool active)
    {
        if (!active)
            StopRecording();
        else
            RefreshCombos();
    }

    public void OnSessionChanged() => RefreshCombos();

    public void Dispose() => StopRecording();
}
