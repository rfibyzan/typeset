# Publishes Typeset as a single NativeAOT exe into v2/publish. Warnings are errors, so any AOT/trim warning fails the run.
$ErrorActionPreference = 'Stop'

# NativeAOT's ILCompiler locates the MSVC linker through vswhere, which is not on PATH by default.
$vsInstaller = 'C:\Program Files (x86)\Microsoft Visual Studio\Installer'
if ($env:PATH -notlike "*$vsInstaller*") { $env:PATH = "$vsInstaller;$env:PATH" }

$v2  = Split-Path -Parent $PSScriptRoot
$out = Join-Path $v2 'publish'

Get-Process Typeset -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq (Join-Path $out 'Typeset.exe') } | Stop-Process -Force

# Directory.Build.props turns warnings into errors, which also promotes the one known, accepted ILCompiler-pin warning
# (Directory.Build.targets pins 8.0.34 for GHSA-p3jp-9v83-76w9). So run with warnings as warnings and fail on any other.
if (Test-Path $out) { Remove-Item (Join-Path $out '*') -Recurse -Force }
$known ="Delete explicit 'Microsoft.DotNet.ILCompiler' package reference"
$prevEap = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
$log = dotnet publish (Join-Path $v2 'src\Typeset.App') -c Release -r win-x64 -o $out -p:TreatWarningsAsErrors=false -p:DebugType=none 2>&1 | ForEach-Object { "$_" }
$code = $LASTEXITCODE; $ErrorActionPreference = $prevEap
$log | ForEach-Object { $_ }
if ($code -ne 0) { throw "dotnet publish failed ($code)" }
# The pin warning has no code (it prints "warning :"), so WarningsNotAsErrors cannot target it. ILC lines read "... analysis warning IL3050: ...", so match any warning/error word.
$bad = $log | Where-Object { $_ -match '\b(warning|error)\b' } | Where-Object { $_ -notlike "*$known*" } | Sort-Object -Unique
if ($bad) { throw ("Unexpected warnings:`n" + ($bad -join "`n")) }

# The linker's native .pdb is not governed by DebugType; the shipped artifact is the exe alone.
Get-ChildItem $out -Filter *.pdb | Remove-Item -Force
$exe = Join-Path $out 'Typeset.exe'
$fontsOut = Join-Path $out 'assets\fonts'
New-Item -ItemType Directory -Force $fontsOut | Out-Null
$fontsSrc = Join-Path (Split-Path -Parent $v2) 'assets\fonts'
Copy-Item (Join-Path $fontsSrc '*.ttf') $fontsOut
Copy-Item (Join-Path $fontsSrc 'OFL.txt') $fontsOut
if (-not (Test-Path $exe)) { throw "Typeset.exe missing from $out" }
'{0}: {1:N2} MB' -f $exe, ((Get-Item $exe).Length / 1MB)
Get-ChildItem $out -File -Recurse | ForEach-Object { '  {0}  {1:N0} bytes' -f $_.FullName.Substring($out.Length + 1), $_.Length }
