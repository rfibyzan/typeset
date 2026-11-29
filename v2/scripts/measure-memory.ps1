# Memory gate for the published Typeset.exe: idle working set (taken 10 s after start, so after the first update check at 3 s
# against a local manifest that offers 9.9.9, which makes the Update Available card state live), after 5 popup open/close cycles, and after 3 Settings
# open/close cycles (GDI and USER object counts are reported after each). All three must be < 15 MB. The working set
# while Settings is open is reported only.
#
# Safety: the machine is in use (Word, browser). The script
#   - works on a temp INI copy whose shortcuts are all remapped to Ctrl+Alt+Shift+F-keys, so it neither collides with
#     Typeset AHK nor steals real shortcuts, and never relies on Win keys;
#   - starts its own throwaway window and only sends a key after verifying that window's process is foreground;
#   - sends Esc only while the popup (a window of the Typeset test process) is foreground;
#   - kills what it started and deletes its temp files at the end.
param(
    [string]$Exe = (Join-Path (Split-Path -Parent $PSScriptRoot) 'publish\Typeset.exe'),
    [string]$Fixture = (Join-Path (Split-Path -Parent $PSScriptRoot) 'tests\Typeset.Core.Tests\Fixtures\typeset-2026-11-18.ini'),
    [double]$LimitMB = 15,
    [int]$Cycles = 5
)
$ErrorActionPreference = 'Stop'

Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class Kb {
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern uint GetGuiResources(IntPtr hProcess, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowW(string cls, string title);
    [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h, uint msg, IntPtr w, IntPtr l);
    public const uint UP = 2;
    public static IntPtr FindOwned(string cls, uint pid) {
        IntPtr h = FindWindowW(cls, null);
        if (h == IntPtr.Zero) return IntPtr.Zero;
        uint p; GetWindowThreadProcessId(h, out p);
        return p == pid ? h : IntPtr.Zero;
    }
    public static uint ForegroundPid() { uint p; GetWindowThreadProcessId(GetForegroundWindow(), out p); return p; }
    public static void Tap(byte vk) { keybd_event(vk, 0, 0, UIntPtr.Zero); keybd_event(vk, 0, UP, UIntPtr.Zero); }
    public static void Chord(byte[] mods, byte vk) {
        foreach (byte m in mods) keybd_event(m, 0, 0, UIntPtr.Zero);
        Tap(vk);
        for (int i = mods.Length - 1; i >= 0; i--) keybd_event(mods[i], 0, UP, UIntPtr.Zero);
    }
}
'@

$VK_CTRL = 0x11; $VK_SHIFT = 0x10; $VK_ALT = 0x12; $VK_F10 = 0x79; $VK_F11 = 0x7A; $VK_ESC = 0x1B

$tmp = Join-Path ([IO.Path]::GetTempPath()) ('typeset-mem-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $tmp | Out-Null
$ini = Join-Path $tmp 'typeset.ini'
$hostScript = Join-Path $tmp 'host.ps1'
$app = $null; $hostProc = $null
$script:exitCode = 0

function Require-Foreground([int]$expectedPid, [string]$what) {
    if ([Kb]::ForegroundPid() -ne $expectedPid) { throw "Aborted: foreground window is not $what (pid $expectedPid). No key was sent." }
}
function Wait-Foreground([int]$expectedPid, [int]$timeoutMs) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt $timeoutMs) {
        if ([Kb]::ForegroundPid() -eq $expectedPid) { return $true }
        Start-Sleep -Milliseconds 50
    }
    return $false
}

try {
    # Temp INI: same content as the fixture (UTF-16 LE with BOM) but every shortcut on an obscure combo.
    $text = [IO.File]::ReadAllText($Fixture, [Text.Encoding]::Unicode)
    $map = [ordered]@{ Format = 'Ctrl+Alt+Shift+F7'; CapTable = 'Ctrl+Alt+Shift+F8'; CapFig = 'Ctrl+Alt+Shift+F9';
                       # Heading is modifiers-only (registered as mods+Left/Right), so it keeps no F-key.
                       Heading = 'Ctrl+Alt+Shift'; Menu = 'Ctrl+Alt+Shift+F10'; Switcher = 'Ctrl+Alt+Shift+F11' }
    foreach ($k in $map.Keys) {
        $pattern = '(?m)^' + $k + '=.*$'
        if ($text -notmatch $pattern) { throw "Fixture has no $k= line" }
        $text = [regex]::Replace($text, $pattern, ($k + '=' + $map[$k]))
    }
    [IO.File]::WriteAllText($ini, $text, (New-Object Text.UnicodeEncoding($false, $true)))

    # Throwaway foreground window in its own powershell process.
    $hostCode = @'
Add-Type -AssemblyName System.Windows.Forms
$f = New-Object Windows.Forms.Form
$f.Text = 'Typeset memory test host'
$f.Width = 400; $f.Height = 120; $f.TopMost = $true
$f.Add_Shown({ $f.Activate() })
[Windows.Forms.Application]::Run($f)
'@
    Set-Content -Path $hostScript -Value $hostCode -Encoding UTF8
    $hostProc = Start-Process powershell.exe -ArgumentList '-NoProfile', '-File', $hostScript -WindowStyle Normal -PassThru
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt 15000) {
        $hostProc.Refresh()
        if ($hostProc.MainWindowHandle -ne [IntPtr]::Zero -and $hostProc.MainWindowTitle -like 'Typeset memory*') { break }
        Start-Sleep -Milliseconds 100
    }
    if ($hostProc.MainWindowTitle -notlike 'Typeset memory*') { throw 'Host window did not appear.' }
    $hostPid = $hostProc.Id

    $manifest = Join-Path $tmp 'update.json'
    $zipUrl = ([Uri](Join-Path $tmp 'Typeset-9.9.9.zip')).AbsoluteUri
    [IO.File]::WriteAllText($manifest, '{"version":"9.9.9","url":"' + $zipUrl + '","notes":"memory test","size":1}')
    $manifestUrl = ([Uri]$manifest).AbsoluteUri
    $app = Start-Process $Exe -ArgumentList '--tray', '--ini',"`"$ini`"", '--update-url', $manifestUrl -PassThru
    Start-Sleep -Seconds 10
    if ($app.HasExited) { throw "Typeset exited early with code $($app.ExitCode)." }

    $app.Refresh()
    $idleMB = $app.WorkingSet64 / 1MB
    'Idle working set (10 s after start, after the update check found 9.9.9): {0:N2} MB' -f $idleMB

    # Bring the host window to the front, then verify before any hotkey.
    [void][Kb]::SetForegroundWindow($hostProc.MainWindowHandle)
    if (-not (Wait-Foreground $hostPid 1500)) {
        # F24 does nothing in Word or browsers; it lifts the foreground lock. Never Alt (toggles Word KeyTips).
        [Kb]::Tap(0x87); [void][Kb]::SetForegroundWindow($hostProc.MainWindowHandle)
    }
    if (-not (Wait-Foreground $hostPid 3000)) { throw 'Could not bring the host window to the foreground; no key was sent.' }

    for ($i = 1; $i -le $Cycles; $i++) {
        Require-Foreground $hostPid 'the test host window'
        [Kb]::Chord([byte[]]@($VK_CTRL, $VK_ALT, $VK_SHIFT), $VK_F11)
        if (-not (Wait-Foreground $app.Id 3000)) { throw "Aborted: popup did not take the foreground on cycle $i. Esc was not sent." }
        Start-Sleep -Milliseconds 300
        Require-Foreground $app.Id 'the Typeset popup'
        [Kb]::Tap($VK_ESC)
        if (-not (Wait-Foreground $hostPid 3000)) { throw "Aborted: foreground did not return to the test host on cycle $i." }
        Start-Sleep -Milliseconds 400
        "  popup cycle $i ok"
    }

    Start-Sleep -Seconds 5
    $app.Refresh()
    $afterMB = $app.WorkingSet64 / 1MB
    'After {0} popup cycles + 5 s: {1:N2} MB' -f $Cycles, $afterMB

    # Settings cycles: Menu combo opens it, 2 s, WM_CLOSE to its window (class Typeset.v2.Settings), 5 s, measure.
    # GDI and USER object counts after each close; a rise of more than 2 between cycle 1 and 3 is a warning only.
    $settingsCycles = 3
    $gdi = @(); $usr = @(); $settingsMBs = @()
    for ($i = 1; $i -le $settingsCycles; $i++) {
        if (-not (Wait-Foreground $hostPid 1500)) {
            [void][Kb]::SetForegroundWindow($hostProc.MainWindowHandle)
            if (-not (Wait-Foreground $hostPid 3000)) { throw "Aborted: test host is not foreground before Settings cycle $i. No key was sent." }
        }
        Require-Foreground $hostPid 'the test host window'
        [Kb]::Chord([byte[]]@($VK_CTRL, $VK_ALT, $VK_SHIFT), $VK_F10)
        Start-Sleep -Seconds 2
        $settings = [Kb]::FindOwned('Typeset.v2.Settings', [uint32]$app.Id)
        if ($settings -eq [IntPtr]::Zero) { throw "Aborted: Settings window did not open on cycle $i. WM_CLOSE was not sent." }
        $app.Refresh()
        if ($i -eq 1) { $openMB = $app.WorkingSet64 / 1MB; 'While Settings is open (informational): {0:N2} MB' -f $openMB }
        [void][Kb]::PostMessageW($settings, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero)
        Start-Sleep -Seconds 5
        if ([Kb]::FindOwned('Typeset.v2.Settings', [uint32]$app.Id) -ne [IntPtr]::Zero) { throw "Settings window did not close on cycle $i." }
        $app.Refresh()
        $settingsMBs += $app.WorkingSet64 / 1MB
        $gdi += [Kb]::GetGuiResources($app.Handle, 0)
        $usr += [Kb]::GetGuiResources($app.Handle, 1)
        '  settings cycle {0}: {1:N2} MB, GDI objects {2}, USER objects {3}' -f $i, $settingsMBs[-1], $gdi[-1], $usr[-1]
    }
    $settingsMB = $settingsMBs[-1]
    'After Settings open/close x{0} + 5 s: {1:N2} MB' -f $settingsCycles, $settingsMB
    if (($gdi[-1] - $gdi[0]) -gt 2 -or ($usr[-1] - $usr[0]) -gt 2) {
        'WARNING: GDI/USER object count grew by more than 2 between cycle 1 and {0} (GDI {1}->{2}, USER {3}->{4}); possible leak.' -f $settingsCycles, $gdi[0], $gdi[-1], $usr[0], $usr[-1]
    }

    $pass = ($idleMB -lt $LimitMB) -and ($afterMB -lt $LimitMB) -and ($settingsMB -lt $LimitMB)
    $verdict = if ($pass) { 'PASS' } else { 'FAIL' }
    '{0}: limit {1} MB' -f $verdict, $LimitMB
    if (-not $pass) { $script:exitCode = 1 }
}
catch {
    [Console]::Error.WriteLine("$_")
    $script:exitCode = 2
}
finally {
    # Only the processes this script started.
    foreach ($p in @($app, $hostProc)) {
        if ($p -and -not $p.HasExited) {
            try { Stop-Process -Id $p.Id -Force -ErrorAction Stop } catch { }
        }
    }
    Start-Sleep -Milliseconds 500
    Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue
}
exit $script:exitCode
