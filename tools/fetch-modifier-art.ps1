# Fetches the game's modifier art (the distinct "art" names of tools/modifier-glyphs.json) from the stats site into local/art.
# Only missing files are downloaded; an answer that is not image/webp is never written.
# Usage: powershell tools/fetch-modifier-art.ps1 [-ArtDir <folder>]
param(
    [string]$ArtDir
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $ArtDir) { $ArtDir = Join-Path $root 'local/art' }
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
# A regex over the file, not ConvertFrom-Json: the table has case-only duplicate ids (PadLockedDoors / PadlockedDoors), which Windows PowerShell 5.1 rejects.
$text = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'modifier-glyphs.json') -Raw -Encoding UTF8
$names = @([regex]::Matches($text, '"art":\s*"([^"]*)"') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
New-Item -ItemType Directory -Force -Path $ArtDir | Out-Null

$fetched = 0; $kept = 0; $failed = 0
foreach ($name in $names) {
    if ($name -cnotmatch '^[a-z0-9_]+\z') { Write-Host "failed $name (bad name)"; $failed++; continue }
    $file = Join-Path $ArtDir ($name + '.webp')
    if (Test-Path -LiteralPath $file -PathType Leaf) { Write-Host "kept $name"; $kept++; continue }
    try {
        $answer = Invoke-WebRequest -UseBasicParsing -Uri "https://outlasttrialsstats.com/game-assets/$name.webp"
        $type = [string]$answer.Headers['Content-Type']
        if ($type -notlike 'image/webp*') { throw "content type $type" }
        $bytes = [byte[]]$answer.Content
        if ($bytes.Length -lt 12 -or [Text.Encoding]::ASCII.GetString($bytes, 0, 4) -ne 'RIFF' -or [Text.Encoding]::ASCII.GetString($bytes, 8, 4) -ne 'WEBP') { throw 'not a webp file' }
        [System.IO.File]::WriteAllBytes($file, $bytes)
        Write-Host "fetched $name"; $fetched++
    }
    catch { Write-Host "failed $name ($($_.Exception.Message))"; $failed++ }
}
Write-Host "art: $($names.Count) names, $fetched fetched, $kept kept, $failed failed -> $ArtDir"
if ($failed -gt 0) { exit 1 }
