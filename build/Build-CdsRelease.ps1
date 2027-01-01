[CmdletBinding()]
param(
    [int]$BuildNumber,
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $root 'dist'
}

$versionInfo = if ($PSBoundParameters.ContainsKey('BuildNumber')) {
    & (Join-Path $PSScriptRoot 'Get-CdsVersion.ps1') -BuildNumber $BuildNumber
} else {
    & (Join-Path $PSScriptRoot 'Get-CdsVersion.ps1')
}

$commit = if ($env:GITHUB_SHA) {
    $env:GITHUB_SHA
} else {
    (git -C $root rev-parse HEAD).Trim()
}

$repository = if ($env:GITHUB_REPOSITORY) {
    "https://github.com/$($env:GITHUB_REPOSITORY)"
} else {
    'https://github.com/RolfEleveld/CryptoDataStore'
}

Write-Host "Building CryptoDataStore $($versionInfo.Version) from $commit"

$project = Join-Path $root 'src\CryptoDataStore.Core\CryptoDataStore.Core.csproj'
dotnet build $project -c Release `
    -p:Version=$($versionInfo.Version) `
    -p:AssemblyVersion="$($versionInfo.FeatureVersion).$($versionInfo.BuildNumber).0" `
    -p:FileVersion="$($versionInfo.FeatureVersion).$($versionInfo.BuildNumber).0" `
    -p:InformationalVersion="$($versionInfo.Version)+$commit"
if ($LASTEXITCODE -ne 0) {
    throw 'dotnet build failed.'
}

$buildOutput = Join-Path $root 'src\CryptoDataStore.Core\bin\Release\net10.0'
$moduleLib = Join-Path $root 'powershell\CryptoDataStore\lib'
if (Test-Path $moduleLib) {
    Remove-Item -Recurse -Force $moduleLib
}
New-Item -ItemType Directory -Path $moduleLib | Out-Null
Get-ChildItem -Path $buildOutput -Filter *.dll | Copy-Item -Destination $moduleLib

if (Test-Path $OutputDirectory) {
    Remove-Item -Recurse -Force $OutputDirectory
}
New-Item -ItemType Directory -Path $OutputDirectory | Out-Null

$packageName = "CryptoDataStore-$($versionInfo.Tag)"
$packageRoot = Join-Path $OutputDirectory $packageName
New-Item -ItemType Directory -Path $packageRoot | Out-Null

$copyItems = @(
    'README.md',
    'SPEC.md',
    'LICENSE',
    'VERSION',
    'Validate-CdsRelease.ps1',
    'powershell',
    'samples\FamilyLockbox.ps1'
)

foreach ($item in $copyItems) {
    $source = Join-Path $root $item
    $destination = Join-Path $packageRoot $item
    $destinationParent = Split-Path -Parent $destination
    if (-not (Test-Path $destinationParent)) {
        New-Item -ItemType Directory -Path $destinationParent | Out-Null
    }
    Copy-Item -Path $source -Destination $destination -Recurse
}

$psd1Path = Join-Path $packageRoot 'powershell\CryptoDataStore\CryptoDataStore.psd1'
$psd1 = Get-Content -Raw -Path $psd1Path
$moduleVersion = if ($versionInfo.Official) { $versionInfo.Version } else { "$($versionInfo.FeatureVersion).0" }
$psd1 = [regex]::Replace($psd1, "ModuleVersion = '[^']+'", "ModuleVersion = '$moduleVersion'")
Set-Content -Path $psd1Path -Value $psd1 -Encoding utf8NoBOM

function Get-CdsSha256([string]$FilePath) {
    (Get-FileHash -Path $FilePath -Algorithm SHA256).Hash.ToLowerInvariant()
}

$hashedFiles = Get-ChildItem -Path $packageRoot -Recurse -File |
    Where-Object { $_.Name -notin @('RELEASE.json', 'SHA256SUMS') } |
    Sort-Object FullName

$fileHashes = [ordered]@{}
foreach ($file in $hashedFiles) {
    $relative = $file.FullName.Substring($packageRoot.Length).TrimStart('\', '/')
    $relative = $relative.Replace('\', '/')
    $fileHashes[$relative] = Get-CdsSha256 $file.FullName
}

$release = [ordered]@{
    name            = 'CryptoDataStore'
    version         = $versionInfo.Version
    tag             = $versionInfo.Tag
    feature_version = $versionInfo.FeatureVersion
    build_number    = $versionInfo.BuildNumber
    official        = [bool]$versionInfo.Official
    commit          = $commit
    repository      = $repository
    built_utc       = [DateTime]::UtcNow.ToString('o')
    package         = "$packageName.zip"
    files           = $fileHashes
}

$releasePath = Join-Path $packageRoot 'RELEASE.json'
$release | ConvertTo-Json -Depth 6 | Set-Content -Path $releasePath -Encoding utf8NoBOM

$sums = New-Object System.Collections.Generic.List[string]
$packageFiles = Get-ChildItem -Path $packageRoot -Recurse -File |
    Where-Object { $_.Name -ne 'SHA256SUMS' } |
    Sort-Object FullName
foreach ($file in $packageFiles) {
    $relative = $file.FullName.Substring($packageRoot.Length).TrimStart('\', '/')
    $relative = $relative.Replace('\', '/')
    $sums.Add("$(Get-CdsSha256 $file.FullName)  $relative")
}
Set-Content -Path (Join-Path $packageRoot 'SHA256SUMS') -Value $sums -Encoding utf8NoBOM

$zipPath = Join-Path $OutputDirectory "$packageName.zip"
if (Test-Path $zipPath) {
    Remove-Item -Force $zipPath
}
Compress-Archive -Path $packageRoot -DestinationPath $zipPath

Copy-Item -Path $releasePath -Destination (Join-Path $OutputDirectory 'RELEASE.json')
Copy-Item -Path (Join-Path $packageRoot 'SHA256SUMS') -Destination (Join-Path $OutputDirectory 'SHA256SUMS')

$zipHash = Get-CdsSha256 $zipPath
Set-Content -Path (Join-Path $OutputDirectory "$packageName.zip.sha256") -Value "$zipHash  $packageName.zip" -Encoding utf8NoBOM

$publishedSums = @(
    "$zipHash  $packageName.zip"
    "$(Get-CdsSha256 (Join-Path $OutputDirectory 'RELEASE.json'))  RELEASE.json"
    "$(Get-CdsSha256 (Join-Path $OutputDirectory 'SHA256SUMS'))  SHA256SUMS"
)
Set-Content -Path (Join-Path $OutputDirectory 'PUBLISHED-SHA256SUMS') -Value $publishedSums -Encoding utf8NoBOM

Write-Host "Release package: $zipPath"
Write-Host "Version: $($versionInfo.Version)"
Write-Host "Tag: $($versionInfo.Tag)"
Write-Host "Commit: $commit"
Write-Host "SHA-256: $zipHash"

[pscustomobject]@{
    Version     = $versionInfo.Version
    Tag         = $versionInfo.Tag
    Commit      = $commit
    PackagePath = $zipPath
    PackageHash = $zipHash
    OutputDirectory = $OutputDirectory
}
