# Copies the game terms (trials.difficulties, trials.programs, trials.variators) from the user's translations checkout
# (kadrxy/translations, MIT; ../translations/locales/<id>.json next to this repo) into the "game" group of each
# locales/<id>.json that exists. "meta" and "app" are kept as they are, untranslated terms (null) too.
# Run by hand; the output is committed. The translations checkout is only read.
# Output: 2-space indent, source key order, UTF-8 without BOM, non-ASCII written literally.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$sourceDir = Join-Path (Split-Path -Parent $root) 'translations/locales'
$targetDir = Join-Path $root 'locales'
$ids = @('tr-TR', 'en-US', 'it-IT', 'zh-CN', 'ru-RU', 'fr-FR', 'de-DE', 'es-ES', 'pl-PL', 'ar-SA')

function Read-Json([string]$path) {
    # .NET reads the UTF-8 (a BOM is skipped); Get-Content would use the ANSI code page in PowerShell 5.1.
    return [System.IO.File]::ReadAllText($path, [System.Text.Encoding]::UTF8) | ConvertFrom-Json
}

function Get-JsonMember($object, [string]$name) {
    $property = $object.PSObject.Properties[$name]
    if ($null -eq $property) { return $null }
    return , $property.Value
}

function Format-JsonString([string]$text) {
    $sb = New-Object System.Text.StringBuilder
    [void]$sb.Append('"')
    foreach ($c in $text.ToCharArray()) {
        $n = [int]$c
        if ($n -eq 34) { [void]$sb.Append('\"') }
        elseif ($n -eq 92) { [void]$sb.Append('\\') }
        elseif ($n -eq 10) { [void]$sb.Append('\n') }
        elseif ($n -eq 13) { [void]$sb.Append('\r') }
        elseif ($n -eq 9) { [void]$sb.Append('\t') }
        elseif ($n -lt 32) { [void]$sb.Append(('\u{0:x4}' -f $n)) }
        else { [void]$sb.Append($c) }
    }
    [void]$sb.Append('"')
    return $sb.ToString()
}

# Objects come as PSCustomObject (ConvertFrom-Json) or as an ordered dictionary (built below).
function Write-JsonValue($value, [string]$indent, [System.Text.StringBuilder]$sb) {
    $inner = $indent + '  '
    if ($null -eq $value) { [void]$sb.Append('null'); return }
    if ($value -is [string]) { [void]$sb.Append((Format-JsonString $value)); return }
    if ($value -is [System.Array]) {
        if ($value.Count -eq 0) { [void]$sb.Append('[]'); return }
        [void]$sb.Append("[`n")
        for ($i = 0; $i -lt $value.Count; $i++) {
            [void]$sb.Append($inner)
            Write-JsonValue $value[$i] $inner $sb
            if ($i -lt $value.Count - 1) { [void]$sb.Append(',') }
            [void]$sb.Append("`n")
        }
        [void]$sb.Append($indent + ']')
        return
    }
    $pairs = @()
    if ($value -is [System.Collections.IDictionary]) {
        foreach ($key in $value.Keys) { $pairs += , @($key, $value[$key]) }
    }
    elseif ($value -is [System.Management.Automation.PSCustomObject]) {
        foreach ($p in $value.PSObject.Properties) { $pairs += , @($p.Name, $p.Value) }
    }
    else { throw "unsupported JSON value: $($value.GetType().FullName)" }
    if ($pairs.Count -eq 0) { [void]$sb.Append('{}'); return }
    [void]$sb.Append("{`n")
    for ($i = 0; $i -lt $pairs.Count; $i++) {
        [void]$sb.Append($inner + (Format-JsonString $pairs[$i][0]) + ': ')
        Write-JsonValue $pairs[$i][1] $inner $sb
        if ($i -lt $pairs.Count - 1) { [void]$sb.Append(',') }
        [void]$sb.Append("`n")
    }
    [void]$sb.Append($indent + '}')
}

$utf8 = New-Object System.Text.UTF8Encoding($false)
foreach ($id in $ids) {
    $target = Join-Path $targetDir ($id + '.json')
    $source = Join-Path $sourceDir ($id + '.json')
    if (-not (Test-Path -LiteralPath $target -PathType Leaf)) { Write-Host "skip ${id}: no $target"; continue }
    if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { Write-Host "skip ${id}: no $source"; continue }

    $trials = Get-JsonMember (Read-Json $source) 'trials'
    $groups = [ordered]@{}
    foreach ($name in @('difficulties', 'programs', 'variators')) {
        $group = if ($null -ne $trials) { Get-JsonMember $trials $name } else { $null }
        if ($null -eq $group) { break }
        $groups[$name] = $group
    }
    if ($groups.Count -ne 3) { Write-Host "skip ${id}: $source has no trials.difficulties, trials.programs and trials.variators"; continue }

    # meta and app stay where they are; game replaces the old one in place, or comes last.
    $out = [ordered]@{}
    $placed = $false
    foreach ($p in (Read-Json $target).PSObject.Properties) {
        if ($p.Name -eq 'game') { $out['game'] = $groups; $placed = $true }
        else { $out[$p.Name] = $p.Value }
    }
    if (-not $placed) { $out['game'] = $groups }

    $sb = New-Object System.Text.StringBuilder
    Write-JsonValue $out '' $sb
    [void]$sb.Append("`n")
    [System.IO.File]::WriteAllText($target, $sb.ToString(), $utf8)
    Write-Host "${id}: game terms from $source"
}
