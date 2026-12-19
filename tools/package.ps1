param(
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$Server = 'https://trials-overlay-server.vercel.app',
    [string]$Out = (Join-Path $env:TEMP 'trials-release'),
    # The DPAPI-protected release key (tools/ReleaseKey writes it); another path only for a test with a temp key.
    [string]$KeyFile = (Join-Path $env:LOCALAPPDATA 'TrialsOverlay-release\signing-key.bin')
)

# Builds a release for a GitHub release: publishes the app with -p:Version into a fresh folder
# <Out>/TrialsOverlay, adds the assets (prepare-assets.ps1) and server.txt, zips the folder as
# <Out>/TrialsOverlay.zip (the asset name the server looks for) and signs it as <Out>/TrialsOverlay.zip.sig
# (the second release asset; spec "A. Self-update", Signing). Never touches the repo's publish/ folder,
# which may hold a personal webhook.txt. Upload both files; never re-upload under an existing tag (bump the
# patch instead).
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
# No leading zeros: the signed version must read exactly as the app's AppVersion.ToString() gives it.
if ($Version -notmatch '^(0|[1-9]\d{0,8})\.(0|[1-9]\d{0,8})\.(0|[1-9]\d{0,8})$') { throw 'Version must be X.Y.Z (no leading zeros)' }
if ([version]$Version -le [version]'1.0.0') { throw 'Version must be newer than 1.0.0 (the unstamped dev default never updates itself)' }
if ($Server -notmatch '^https://[A-Za-z0-9.-]+/?$') { throw 'Server must be an https origin' }

# Signs a release zip with the release key (ECDSA P-256, SHA-256, IEEE P1363 r || s, 64 bytes) over the UTF-8
# bytes of "trials-overlay-update<LF><version><LF><sha256 lowercase hex>", checks the signature with the public
# key the app embeds (SubjectPublicKeyInfo, base64) and writes its base64 to $SigPath. The key file holds the
# DPAPI-protected (current user, entropy "trials-overlay-release-signing") bytes D || X || Y (32 bytes each);
# it is never printed, copied or logged, and its bytes are zeroed before returning.
function Write-UpdateSignature {
    param(
        [Parameter(Mandatory = $true)][string]$Zip,
        [Parameter(Mandatory = $true)][string]$Version,
        [Parameter(Mandatory = $true)][string]$KeyFile,
        [Parameter(Mandatory = $true)][string]$PublicKey,
        [Parameter(Mandatory = $true)][string]$SigPath
    )
    if (-not (Test-Path -LiteralPath $KeyFile -PathType Leaf)) {
        throw "Release signing key not found: $KeyFile (a release is never built unsigned)"
    }
    # A P-256 SubjectPublicKeyInfo: a fixed 27-byte prefix (ending in 0x04, an uncompressed point), then X and Y.
    $spki = [Convert]::FromBase64String($PublicKey)
    $prefix = '3059301306072a8648ce3d020106082a8648ce3d03010703420004'
    $actual = -join ($spki[0..26] | ForEach-Object { $_.ToString('x2') })
    if ($spki.Length -ne 91 -or $actual -ne $prefix) { throw 'The embedded public key is not a P-256 SubjectPublicKeyInfo' }

    $sha = (Get-FileHash -Algorithm SHA256 -LiteralPath $Zip).Hash.ToLowerInvariant()
    $message = [Text.Encoding]::UTF8.GetBytes("trials-overlay-update`n$Version`n$sha")

    Add-Type -AssemblyName System.Security
    $entropy = [Text.Encoding]::UTF8.GetBytes('trials-overlay-release-signing')
    $plain = $null
    $d = New-Object byte[] 32
    $signer = $null
    $verifier = $null
    try {
        $plain = [Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($KeyFile), $entropy,
            [Security.Cryptography.DataProtectionScope]::CurrentUser)
        if ($plain.Length -ne 96) { throw 'The signing key file does not hold D || X || Y (96 bytes)' }
        [Array]::Copy($plain, 0, $d, 0, 32)
        $x = New-Object byte[] 32
        $y = New-Object byte[] 32
        [Array]::Copy($plain, 32, $x, 0, 32)
        [Array]::Copy($plain, 64, $y, 0, 32)
        $q = New-Object Security.Cryptography.ECPoint
        $q.X = $x
        $q.Y = $y
        $keyParams = New-Object Security.Cryptography.ECParameters
        $keyParams.Curve = [Security.Cryptography.ECCurve+NamedCurves]::nistP256
        $keyParams.D = $d
        $keyParams.Q = $q
        $signer = [Security.Cryptography.ECDsa]::Create($keyParams)
        $sig = $signer.SignData($message, [Security.Cryptography.HashAlgorithmName]::SHA256)
        if ($sig.Length -ne 64) { throw 'The signature is not 64 bytes (IEEE P1363 r || s)' }

        # Checked with the public half the app embeds, not with the key file's: a wrong key file fails here.
        $px = New-Object byte[] 32
        $py = New-Object byte[] 32
        [Array]::Copy($spki, 27, $px, 0, 32)
        [Array]::Copy($spki, 59, $py, 0, 32)
        $pq = New-Object Security.Cryptography.ECPoint
        $pq.X = $px
        $pq.Y = $py
        $publicParams = New-Object Security.Cryptography.ECParameters
        $publicParams.Curve = [Security.Cryptography.ECCurve+NamedCurves]::nistP256
        $publicParams.Q = $pq
        $verifier = [Security.Cryptography.ECDsa]::Create($publicParams)
        if (-not $verifier.VerifyData($message, $sig, [Security.Cryptography.HashAlgorithmName]::SHA256)) {
            throw 'The signature does not verify with the public key the app embeds (wrong key file?)'
        }
        [IO.File]::WriteAllText($SigPath, [Convert]::ToBase64String($sig), (New-Object Text.ASCIIEncoding))
    }
    finally {
        if ($null -ne $plain) { [Array]::Clear($plain, 0, $plain.Length) }
        [Array]::Clear($d, 0, $d.Length)
        if ($null -ne $signer) { $signer.Dispose() }
        if ($null -ne $verifier) { $verifier.Dispose() }
    }
}

$stage = Join-Path $Out 'TrialsOverlay'
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
New-Item -ItemType Directory -Force $stage | Out-Null

dotnet publish (Join-Path $root 'src/TrialsOverlay.App') -c Release -r win-x64 --self-contained false `
    -p:PublishSingleFile=true -p:DebugType=none -p:Version=$Version -o $stage
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }

& (Join-Path $PSScriptRoot 'prepare-assets.ps1') -Publish $stage
Set-Content -Path (Join-Path $stage 'server.txt') -Value $Server -Encoding ascii -NoNewline

if (Get-ChildItem $stage -Recurse -File | Where-Object Name -eq 'webhook.txt') { throw 'webhook.txt must not ship' }

$zip = Join-Path $Out 'TrialsOverlay.zip'
$sigPath = Join-Path $Out 'TrialsOverlay.zip.sig'
# A signature left from an earlier run must never sit next to a new zip.
if (Test-Path $sigPath) { Remove-Item -Force $sigPath }
if (Test-Path $zip) { Remove-Item -Force $zip }
Compress-Archive -Path $stage -DestinationPath $zip

# The public key the app embeds (src/TrialsOverlay.Core/UpdateSignature.cs, UpdateSignature.PublicKeyBase64).
$source = Get-Content -Raw -LiteralPath (Join-Path $root 'src/TrialsOverlay.Core/UpdateSignature.cs')
$match = [regex]::Match($source, 'PublicKeyBase64\s*=\s*"([A-Za-z0-9+/=]+)"')
if (-not $match.Success) { throw 'UpdateSignature.PublicKeyBase64 not found' }
Write-UpdateSignature -Zip $zip -Version $Version -KeyFile $KeyFile -PublicKey $match.Groups[1].Value -SigPath $sigPath

Write-Output $zip
Write-Output $sigPath
