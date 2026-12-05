# Builds the release zip for the <Version> in Directory.Build.props from a fresh publish: release\Typeset-<ver>\ ->
# release\Typeset-<ver>.zip, then prints the size, SHA-256 and the update.json text (-Notes is its notes) and writes that
# text to release\update-<ver>.json. Never touches the repo-root update.json.
param([string]$Notes = 'Typeset 2.0: native rewrite. No WebView, idles under 15 MB, built-in updates.')
$ErrorActionPreference = 'Stop'
$v2   = Split-Path -Parent $PSScriptRoot
$root = Split-Path -Parent $v2
$props = Get-Content (Join-Path $v2 'Directory.Build.props') -Raw
if ($props -notmatch '<Version>([^<]+)</Version>') { throw 'No <Version> in Directory.Build.props' }
$ver = $Matches[1]
if ($ver.Contains('-')) { throw "Version '$ver' is a pre-release; set a final <Version> first" }

$ErrorActionPreference = 'Continue'
dotnet test (Join-Path $v2 'tests\Typeset.Core.Tests')
$testCode = $LASTEXITCODE
$ErrorActionPreference = 'Stop'
if ($testCode -ne 0) { throw "Core tests failed ($testCode); not packaging" }

& (Join-Path $PSScriptRoot 'publish.ps1')
if ($LASTEXITCODE -ne 0 -and $null -ne $LASTEXITCODE) { throw "publish.ps1 failed ($LASTEXITCODE)" }

$pub = Join-Path $v2 'publish'
$rel = Join-Path $root 'release'
$name = "Typeset-$ver"
$stage = Join-Path $rel $name
$zip = Join-Path $rel "$name.zip"
New-Item -ItemType Directory -Force $rel | Out-Null
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
if (Test-Path $zip) { Remove-Item $zip -Force }
New-Item -ItemType Directory $stage | Out-Null
Copy-Item (Join-Path $pub 'Typeset.exe') $stage
New-Item -ItemType Directory (Join-Path $stage 'assets\fonts') -Force | Out-Null
Copy-Item (Join-Path $pub 'assets\fonts\*') (Join-Path $stage 'assets\fonts')

if (-not (Test-Path (Join-Path $stage 'Typeset.exe'))) { throw 'Typeset.exe missing from the staged folder' }
if (-not (Get-ChildItem (Join-Path $stage 'assets\fonts') -Filter *.ttf)) { throw 'No fonts in the staged folder' }
if (-not (Test-Path (Join-Path $stage 'assets\fonts\OFL.txt'))) { throw 'OFL.txt missing from the staged folder' }
$ini = Get-ChildItem $stage -Recurse -Filter *.ini
if ($ini) { throw ("The release must not contain *.ini:`n" + ($ini.FullName -join "`n")) }

# Zip with forward-slash entries and the top folder inside (the 1.0.17 installer finds the inner dir with Typeset.exe).
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$za = [IO.Compression.ZipFile]::Open($zip, 'Create')
try {
    Get-ChildItem $stage -Recurse -File | ForEach-Object {
        $entry = $name + '/' + $_.FullName.Substring($stage.Length + 1).Replace('\', '/')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($za, $_.FullName, $entry, [IO.Compression.CompressionLevel]::Optimal)
    }
} finally { $za.Dispose() }

$za = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    $names = @($za.Entries | ForEach-Object { $_.FullName })
    $badEntry = $names | Where-Object { -not $_.StartsWith("$name/") -or $_.EndsWith('.ini', 'OrdinalIgnoreCase') }
    if ($badEntry) { throw ("Unexpected zip entries:`n" + ($badEntry -join "`n")) }
    if ($names -notcontains "$name/Typeset.exe") { throw "$name/Typeset.exe missing from the zip" }
} finally { $za.Dispose() }

$size = (Get-Item $zip).Length
$sha = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
$json = [ordered]@{
    version = $ver
    url     = "https://github.com/rfibyzan/typeset/releases/download/v$ver/$name.zip"
    notes   = $Notes
    size    = $size
    sha256  = $sha
} | ConvertTo-Json
$jsonPath = Join-Path $rel "update-$ver.json"
[IO.File]::WriteAllText($jsonPath, $json + "`n", (New-Object Text.UTF8Encoding($false)))
''
"Zip:    $zip"
"Size:   $size bytes"
"SHA256: $sha"
"update.json (also written to $jsonPath):"
$json
