[CmdletBinding()]
param(
    [string]$Path = $PSScriptRoot,
    [switch]$CheckGitHub
)

$ErrorActionPreference = 'Stop'

function Get-CdsSha256([string]$FilePath) {
    (Get-FileHash -Path $FilePath -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Resolve-CdsReleaseRoot([string]$InputPath) {
    $resolved = Resolve-Path $InputPath
    $item = Get-Item $resolved
    if ($item.PSIsContainer) {
        if (Test-Path (Join-Path $item.FullName 'RELEASE.json')) {
            return $item.FullName
        }
        $nested = Get-ChildItem -Path $item.FullName -Directory | Where-Object {
            Test-Path (Join-Path $_.FullName 'RELEASE.json')
        } | Select-Object -First 1
        if ($nested) {
            return $nested.FullName
        }
        throw "RELEASE.json was not found under $($item.FullName)."
    }

    if ($item.Extension -eq '.zip') {
        $extract = Join-Path ([IO.Path]::GetTempPath()) ("cds-validate-" + [guid]::NewGuid().ToString('n'))
        Expand-Archive -Path $item.FullName -DestinationPath $extract
        return Resolve-CdsReleaseRoot $extract
    }

    throw "Validate a release directory or zip. Received: $InputPath"
}

$resolvedInput = Resolve-Path $Path
$inputItem = Get-Item $resolvedInput
if (-not $inputItem.PSIsContainer -and $inputItem.Extension -eq '.zip') {
    $sidecar = "$($inputItem.FullName).sha256"
    if (Test-Path $sidecar) {
        $sidecarLine = (Get-Content -Path $sidecar | Select-Object -First 1)
        if ($sidecarLine -notmatch '^([0-9a-f]{64})  (.+)$') {
            throw "Unreadable zip hash file: $sidecar"
        }
        $expectedZipHash = $Matches[1]
        $actualZipHash = Get-CdsSha256 $inputItem.FullName
        if ($actualZipHash -ne $expectedZipHash) {
            throw "Zip hash mismatch for $($inputItem.Name): expected $expectedZipHash, found $actualZipHash"
        }
        Write-Host "Zip SHA-256 matches $($inputItem.Name)"
    }
}

$releaseRoot = Resolve-CdsReleaseRoot $Path
$releasePath = Join-Path $releaseRoot 'RELEASE.json'
$sumsPath = Join-Path $releaseRoot 'SHA256SUMS'

if (-not (Test-Path $releasePath)) { throw "Missing RELEASE.json in $releaseRoot" }
if (-not (Test-Path $sumsPath)) { throw "Missing SHA256SUMS in $releaseRoot" }

$release = Get-Content -Raw -Path $releasePath | ConvertFrom-Json
$failures = New-Object System.Collections.Generic.List[string]

foreach ($line in Get-Content -Path $sumsPath) {
    if ([string]::IsNullOrWhiteSpace($line)) { continue }
    if ($line -notmatch '^([0-9a-f]{64})  (.+)$') {
        $failures.Add("Unreadable SHA256SUMS line: $line")
        continue
    }
    $expected = $Matches[1]
    $relative = $Matches[2]
    $filePath = Join-Path $releaseRoot ($relative.Replace('/', [IO.Path]::DirectorySeparatorChar))
    if (-not (Test-Path $filePath)) {
        $failures.Add("Missing file: $relative")
        continue
    }
    $actual = Get-CdsSha256 $filePath
    if ($actual -ne $expected) {
        $failures.Add("Hash mismatch for ${relative}: expected $expected, found $actual")
    }
}

foreach ($property in $release.files.PSObject.Properties) {
    $relative = $property.Name
    $expected = [string]$property.Value
    $filePath = Join-Path $releaseRoot ($relative.Replace('/', [IO.Path]::DirectorySeparatorChar))
    if (-not (Test-Path $filePath)) {
        $failures.Add("RELEASE.json lists a missing file: $relative")
        continue
    }
    $actual = Get-CdsSha256 $filePath
    if ($actual -ne $expected) {
        $failures.Add("RELEASE.json hash mismatch for ${relative}: expected $expected, found $actual")
    }
}

if ($CheckGitHub) {
    $commitUrl = "$($release.repository.TrimEnd('/'))/commit/$($release.commit)"
    $apiUrl = $release.repository -replace 'https://github.com/', 'https://api.github.com/repos/'
    $apiUrl = "$apiUrl/commits/$($release.commit)"
    try {
        $commit = Invoke-RestMethod -Uri $apiUrl -Headers @{ 'User-Agent' = 'CryptoDataStore-Validate' }
        if ($commit.sha -ne $release.commit) {
            $failures.Add("GitHub commit $($release.commit) did not match the public record.")
        } else {
            Write-Host "GitHub commit matches: $commitUrl"
        }
    } catch {
        $failures.Add("GitHub commit lookup failed for $($release.commit): $($_.Exception.Message)")
    }

    if ($release.official) {
        $tagApi = ($release.repository -replace 'https://github.com/', 'https://api.github.com/repos/') + "/git/ref/tags/$($release.tag)"
        try {
            $tag = Invoke-RestMethod -Uri $tagApi -Headers @{ 'User-Agent' = 'CryptoDataStore-Validate' }
            $tagCommit = $tag.object.sha
            if ($tag.object.type -eq 'tag') {
                $annotated = Invoke-RestMethod -Uri $tag.object.url -Headers @{ 'User-Agent' = 'CryptoDataStore-Validate' }
                $tagCommit = $annotated.object.sha
            }
            if ($tagCommit -ne $release.commit) {
                $failures.Add("Tag $($release.tag) points at $tagCommit, and RELEASE.json records $($release.commit).")
            } else {
                Write-Host "GitHub tag $($release.tag) matches commit $($release.commit)"
            }
        } catch {
            $failures.Add("GitHub tag lookup failed for $($release.tag): $($_.Exception.Message)")
        }
    }
}

Write-Host "Release: $($release.name) $($release.version)"
Write-Host "Tag: $($release.tag)"
Write-Host "Commit: $($release.commit)"
Write-Host "Repository: $($release.repository)"

if ($failures.Count -gt 0) {
    $failures | ForEach-Object { Write-Host "FAIL: $_" }
    throw "Release validation failed with $($failures.Count) error(s)."
}

Write-Host 'Release validation succeeded. The files match the recorded SHA-256 hashes.'
