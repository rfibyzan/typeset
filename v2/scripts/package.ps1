# Builds the 2.0.0 release zip from a fresh publish: release\Typeset-2.0.0\ -> release\Typeset-2.0.0.zip, then prints the
# size, SHA-256 and the update.json text, and writes that text to release\update-2.0.0.json. Never touches the repo-root update.json.
$ErrorActionPreference = 'Stop'
$v2   = Split-Path -Parent $PSScriptRoot
$root = Split-Path -Parent $v2
$props = Get-Content (Join-Path $v2 'Directory.Build.props') -Raw
if ($props -notmatch '<Version>([^<]+)</Version>') { throw 'No <Version> in Directory.Build.props' }
$ver = $Matches[1]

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

$size = (Get-Item $zip).Length
$sha = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
$json = @"
{
  "version": "$ver",
  "url": "https://github.com/rfibyzan/typeset/releases/download/v$ver/$name.zip",
  "notes": "Typeset 2.0: native rewrite. No WebView, idles under 15 MB, built-in updates.",
  "size": $size,
  "sha256": "$sha"
}
"@
$jsonPath = Join-Path $rel "update-$ver.json"
[IO.File]::WriteAllText($jsonPath, $json + "`n", (New-Object Text.UTF8Encoding($false)))
''
"Zip:    $zip"
"Size:   $size bytes"
"SHA256: $sha"
"update.json (also written to $jsonPath):"
$json
