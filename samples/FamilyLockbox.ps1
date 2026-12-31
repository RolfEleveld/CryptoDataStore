# Family lockbox sample
# Four family members each receive one partial key.
# If one member is not around, the three remaining members unite their shares
# to unlock the lockbox. The lockbox contains the other keys.

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Import-Module (Join-Path $root 'powershell\CryptoDataStore\CryptoDataStore.psd1') -Force

$work = Join-Path $root 'samples\out-family-lockbox'
if (Test-Path $work) {
    Remove-Item -Recurse -Force $work
}
New-Item -ItemType Directory -Path $work | Out-Null

$otherKeys = Join-Path $work 'other-keys.txt'
@(
    'archive-key-photos=example-photos-key'
    'archive-key-documents=example-documents-key'
    'archive-key-backups=example-backups-key'
) | Set-Content -Path $otherKeys -Encoding utf8

$family = @('Alex', 'Blair', 'Casey', 'Drew')
$lockbox = Join-Path $work 'lockbox'
$result = Protect-CdsArchive -Path $otherKeys -OutputDirectory $lockbox -ShareThreshold 3 -ShareCount 4 -ShareLabel $family

Write-Host "Lockbox created: $($result.ManifestPath)"
Write-Host "Shares issued:"
for ($i = 0; $i -lt $family.Count; $i++) {
    Write-Host ("  {0}: {1}" -f $family[$i], $result.SharePaths[$i])
}

# Alex is not around. Blair, Casey, and Drew unite their partial keys.
$remaining = $result.SharePaths[1..3]
$opened = Join-Path $work 'opened-by-three'
$files = @(Unprotect-CdsArchive -ManifestPath $result.ManifestPath -SharePath $remaining -OutputDirectory $opened)
Write-Host "Three remaining members unlocked the lockbox:"
Get-Content $files[0] | ForEach-Object { Write-Host "  $_" }

# Two shares must fail closed.
$failed = $false
try {
    Unprotect-CdsArchive -ManifestPath $result.ManifestPath -SharePath $result.SharePaths[1..2] -OutputDirectory (Join-Path $work 'opened-by-two') | Out-Null
} catch {
    $failed = $true
    Write-Host "Two shares were not enough, as required."
}

if (-not $failed) {
    throw 'Family lockbox sample failed: two shares opened the lockbox.'
}

Write-Host 'Family lockbox sample succeeded.'
