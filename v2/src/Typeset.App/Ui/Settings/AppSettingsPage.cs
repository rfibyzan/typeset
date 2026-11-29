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

        int y = c.PageTitle(top, "Settings", "Shortcuts and app info.") + c.S(8);
        int gap = c.S(6);
        int cardBottom = _updateCard.Paint(c, y);
        if (cardBottom > y)
            y = cardBottom + gap;
        y = PaintTheme(c, y) + gap;
        y = PaintAlwaysOnTop(c, y) + gap;
        y = PaintShortcuts(c, y) + gap;
        y = PaintBackup(c, y) + gap;
        y = PaintReset(c, y) + c.S(8);

        int height = c.S(16);
        PaintVersionLine(c, y, height);
        return y + height + c.S(4);
    }

    /// <summary>.app-ver: <c>Typeset v&lt;ver&gt; • View Changelog • Check for updates</c>, centered; the two links are underlined and turn accent on hover.</summary>
    private void PaintVersionLine(Canvas c, int top, int height)
    {
        SettingsTheme t = c.Theme;
        nint plain = c.Fonts.MonoSmall, link = c.Fonts.MonoSmallUnderline;
        string head = $"Typeset v{AppVersion.Current} • ";
        const string changelog = "View Changelog", check = "Check for updates";
        int headWidth = c.TextWidth(head, plain), sepWidth = c.TextWidth(" • ", plain);
        int changelogWidth = c.TextWidth(changelog, link), checkWidth = c.TextWidth(check, link);
        int x = Math.Max(0, (c.Width - (headWidth + changelogWidth + sepWidth + checkWidth)) / 2);

        c.Text(new RECT { Left = x, Top = top, Right = x + headWidth, Bottom = top + height }, head, plain, t.P.Subtle);
        x += headWidth;
        x = VersionLink(c, x, top, height, changelog, changelogWidth, () => UpdateCard.OpenChangelog(_w.Updates?.Offer, _w.Hwnd)) + sepWidth;
        c.Text(new RECT { Left = x - sepWidth, Top = top, Right = x, Bottom = top + height }, " • ", plain, t.P.Subtle);
        VersionLink(c, x, top, height, check, checkWidth, () => _w.Updates?.CheckNow(true));
    }

    private static int VersionLink(Canvas c, int x, int top, int height, string text, int width, Action onClick)
    {
        RECT r = new() { Left = x, Top = top, Right = x + width, Bottom = top + height };
        bool hover = c.Hit(r, onClick);
        c.Text(r, text, c.Fonts.MonoSmallUnderline, hover ? c.Theme.P.Accent : c.Theme.P.Subtle);
        return r.Right;
    }

    private static int RowHeight(Canvas c) => c.S(6) + c.ControlHeight + c.S(6);

    private int PaintTheme(Canvas c, int top)
    {
        int rowHeight = RowHeight(c);
        RECT card = Canvas.Rect(0, top, c.Width, c.S(1) + rowHeight + c.S(1));
        c.Card(card);
        RowLabel(c, card, top + c.S(1), rowHeight, "Theme");
        int width = c.SegmentWidth(ThemeLabels);
        int ctlTop = top + c.S(1) + (rowHeight - c.ControlHeight) / 2;
        c.Segment(Canvas.Rect(card.Right - c.S(14) - width, ctlTop, width, c.ControlHeight), ThemeLabels,
            Store.IsDarkTheme ? 1 : 0, SetTheme);
        return card.Bottom;
    }

    private int PaintAlwaysOnTop(Canvas c, int top)
    {
        int rowHeight = RowHeight(c);
        RECT card = Canvas.Rect(0, top, c.Width, c.S(1) + rowHeight + c.S(1) + rowHeight + c.S(1));
        c.Card(card);
        int switchLeft = card.Right - c.S(14) - c.S(28);
        int y = top + c.S(1);
        RowLabel(c, card, y, rowHeight, "Always on Top");
        bool on = Store.AlwaysOnTop;
        c.Switch(Canvas.Rect(switchLeft, y, c.S(28), rowHeight), on, () => SetAlwaysOnTop(!on));

        y += rowHeight;
        c.Divider(card.Left + c.S(1), card.Right - c.S(1), y);
        y += c.S(1);
        // As in 1.0.17: a partial selection gets font, size, style and color only.
        RECT label = new() { Left = card.Left + c.S(14), Top = y, Right = switchLeft - c.S(10), Bottom = y + rowHeight };
        c.Text(label, "Smart Inline Format", c.Fonts.BodyMedium, c.Theme.P.Text);
        int nameWidth = c.TextWidth("Smart Inline Format", c.Fonts.BodyMedium);
        c.Text(new RECT { Left = label.Left + nameWidth + c.S(6), Top = y, Right = label.Right, Bottom = label.Bottom },
            "· partial selection keeps paragraph spacing", c.Fonts.Small, c.Theme.Dim);
        bool inline = Store.SmartInline;
        c.Switch(Canvas.Rect(switchLeft, y, c.S(28), rowHeight), inline, () => SetSmartInline(!inline));
        return card.Bottom;
    }

    private static void RowLabel(Canvas c, RECT card, int rowTop, int rowHeight, string text) =>
        c.Text(new RECT { Left = card.Left + c.S(14), Top = rowTop, Right = card.Right - c.S(14), Bottom = rowTop + rowHeight },
            text, c.Fonts.BodyMedium, c.Theme.P.Text);

    private int PaintShortcuts(Canvas c, int top)
    {
        SettingsTheme t = c.Theme;
        int rowHeight = c.S(26);
        int noteHeight = c.S(4) + c.S(14) + c.S(5);
        int headingBottom = top + c.S(7) + c.S(14);
        int bottom = headingBottom + Rows.Length * rowHeight + (Rows.Length - 1) + noteHeight + c.S(1);
        RECT card = Canvas.Rect(0, top, c.Width, bottom - top);
        c.Card(card);
        c.CardHeading(card, "Global Keyboard Shortcuts");

        int y = headingBottom;
        int editWidth = c.TextWidth("Edit", c.Fonts.Small) + c.S(8);
        for (int i = 0; i < Rows.Length; i++)
        {
            if (i > 0)
            {
                c.Divider(card.Left + c.S(1), card.Right - c.S(1), y);
                y += c.S(1);
            }
            int row = i;
            bool recording = _recording == i;
            RECT rowRect = Canvas.Rect(card.Left + c.S(1), y, card.Right - card.Left - c.S(2), rowHeight);
            int rowBg = t.P.Panel;
            if (recording)
            {
                rowBg = Gdi.Blend(t.P.Panel, t.P.Accent, 0.12);
                c.Fill(rowRect, rowBg);
            }

            c.Text(new RECT { Left = card.Left + c.S(14), Top = y, Right = card.Right - c.S(14), Bottom = y + rowHeight },
                Rows[i].Label, c.Fonts.Body, t.P.Text);

            RECT edit = Canvas.Rect(card.Right - c.S(14) - editWidth + c.S(4), y, editWidth, rowHeight);
            bool hover = c.Hit(edit, () => StartRecording(row));
            c.Text(new RECT { Left = edit.Left, Top = y, Right = edit.Right - c.S(4), Bottom = y + rowHeight }, "Edit", c.Fonts.Small,
                hover ? t.P.Accent : t.Dim, DT_RIGHT);

            int comboRight = edit.Left - c.S(10);
            int comboColor = t.P.Accent;
            string combo = _combos[i];
            if (recording)
            {
                double phase = Environment.TickCount64 % 1000 / 1000.0;
                comboColor = Gdi.Blend(rowBg, t.P.Accent, 0.45 + 0.55 * Math.Abs(2 * phase - 1));
                combo = "Press a new shortcut… (Esc to cancel)";
            }
            c.Text(new RECT { Left = card.Left + c.S(120), Top = y, Right = comboRight, Bottom = y + rowHeight }, combo, c.Fonts.Mono,
                comboColor, DT_RIGHT | DT_END_ELLIPSIS);
            y += rowHeight;
        }

        c.Text(new RECT { Left = card.Left + c.S(14), Top = y + c.S(4), Right = card.Right - c.S(14), Bottom = y + c.S(4) + c.S(14) },
            _recording >= 0
                ? "Combos used by other apps can't be captured."
                : "Click Edit, then press a new shortcut. Shortcuts already in use will be rejected with a warning.",
            c.Fonts.Small, t.P.Subtle, DT_LEFT | DT_END_ELLIPSIS);
        return card.Bottom;
    }

    private int PaintBackup(Canvas c, int top)
    {
        SettingsTheme t = c.Theme;
        int rowHeight = RowHeight(c);
        int noteHeight = c.S(4) + c.S(14) + c.S(5);
        RECT card = Canvas.Rect(0, top, c.Width, c.S(1) + rowHeight + noteHeight + c.S(1));
        c.Card(card);
        RowLabel(c, card, top + c.S(1), rowHeight, "Preset Backup");

        int ctlTop = top + c.S(1) + (rowHeight - c.ControlHeight) / 2;
        int importWidth = c.ButtonWidth("Import");
        int exportWidth = c.ButtonWidth("Export");
        int x = card.Right - c.S(14) - importWidth;
        c.Button(Canvas.Rect(x, ctlTop, importWidth, c.ControlHeight), "Import", ButtonStyle.Normal, ImportPresets);
        x -= c.S(6) + exportWidth;
        c.Button(Canvas.Rect(x, ctlTop, exportWidth, c.ControlHeight), "Export", ButtonStyle.Normal, ExportPresets);

        int noteTop = top + c.S(1) + rowHeight + c.S(4);
        c.Text(new RECT { Left = card.Left + c.S(14), Top = noteTop, Right = card.Right - c.S(14), Bottom = noteTop + c.S(14) },
            "Save presets to JSON (cloud drive syncs PCs). Import merges the file here.", c.Fonts.Small, t.P.Subtle, DT_LEFT | DT_END_ELLIPSIS);
        return card.Bottom;
    }

    private int PaintReset(Canvas c, int top)
    {
        SettingsTheme t = c.Theme;
        int height = c.S(1) + c.S(7) + c.S(30) + c.S(7) + c.S(1);
        RECT card = Canvas.Rect(0, top, c.Width, height);
        c.Box(card, t.P.Panel, Gdi.Blend(t.P.Panel, t.Danger, 0.3), c.S(12));
        _resetCard = c.ToWindow(card);

        int textLeft = card.Left + c.S(14);
        int nameTop = top + c.S(1) + c.S(7);
        c.Text(new RECT { Left = textLeft, Top = nameTop, Right = card.Right - c.S(120), Bottom = nameTop + c.S(16) },
            "Reset", c.Fonts.BodyMedium, t.P.Text);
        c.Text(new RECT { Left = textLeft, Top = nameTop + c.S(17), Right = card.Right - c.S(120), Bottom = nameTop + c.S(30) },
            "Restore all presets and settings to defaults", c.Fonts.Small, t.P.Muted, DT_LEFT | DT_END_ELLIPSIS);

        int width = c.ButtonWidth("Reset", style: ButtonStyle.Danger);
        int ctlTop = top + (height - c.ControlHeight) / 2;
        c.Button(Canvas.Rect(card.Right - c.S(14) - width, ctlTop, width, c.ControlHeight), "Reset", ButtonStyle.Danger, AskReset);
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
