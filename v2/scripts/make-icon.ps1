<#
.SYNOPSIS
  Packs the PNG icon sources into one .ico with a PNG-compressed entry per size.
.DESCRIPTION
  Every *.png in -Source becomes one entry, sorted by size. Sizes come from the PNG header, so the file names are free.
  The sources are exported from docs/design/typeset-ui.figcraft: the Filled "t" for 32 px and up, the Tray "t" below.
.EXAMPLE
  ./v2/scripts/make-icon.ps1 -Source assets/icon -Out assets/typeset.ico
#>
param(
    [Parameter(Mandatory)] [string]$Source,
    [Parameter(Mandatory)] [string]$Out
)
$ErrorActionPreference = 'Stop'

function Get-PngSize([byte[]]$bytes) {
    # IHDR: width and height are big-endian UInt32 at offsets 16 and 20.
    $w = ([int]$bytes[16] -shl 24) -bor ([int]$bytes[17] -shl 16) -bor ([int]$bytes[18] -shl 8) -bor [int]$bytes[19]
    $h = ([int]$bytes[20] -shl 24) -bor ([int]$bytes[21] -shl 16) -bor ([int]$bytes[22] -shl 8) -bor [int]$bytes[23]
    return @($w, $h)
}

$entries = Get-ChildItem -Path $Source -Filter *.png | ForEach-Object {
    $bytes = [IO.File]::ReadAllBytes($_.FullName)
    $size = Get-PngSize $bytes
    if ($size[0] -gt 256 -or $size[1] -gt 256) { throw "$($_.Name) is $($size[0])x$($size[1]); an icon entry is at most 256." }
    [pscustomobject]@{ Name = $_.Name; Width = $size[0]; Height = $size[1]; Bytes = $bytes }
} | Sort-Object Width

if (-not $entries) { throw "No PNG files in $Source." }
$dupes = $entries | Group-Object Width | Where-Object Count -gt 1
if ($dupes) { throw "Two sources share a size: $(($dupes | ForEach-Object { $_.Group.Name -join ', ' }) -join '; ')" }

$stream = New-Object IO.MemoryStream
$w = New-Object IO.BinaryWriter($stream)
$w.Write([UInt16]0); $w.Write([UInt16]1); $w.Write([UInt16]$entries.Count)
$offset = 6 + 16 * $entries.Count
foreach ($e in $entries) {
    $w.Write([byte]($e.Width % 256)); $w.Write([byte]($e.Height % 256))
    $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([UInt16]1); $w.Write([UInt16]32)
    $w.Write([UInt32]$e.Bytes.Length); $w.Write([UInt32]$offset)
    $offset += $e.Bytes.Length
}
foreach ($e in $entries) { $w.Write($e.Bytes) }
$w.Flush()
$path = [IO.Path]::GetFullPath([IO.Path]::Combine((Get-Location).Path, $Out))
[IO.File]::WriteAllBytes($path, $stream.ToArray())
"Packed " + (($entries | ForEach-Object { "$($_.Width)" }) -join ", ") + " px into $path"
