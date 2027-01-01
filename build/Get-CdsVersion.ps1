[CmdletBinding()]
param(
    [int]$BuildNumber
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$featureVersion = (Get-Content -Raw -Path (Join-Path $root 'VERSION')).Trim()

if ($featureVersion -notmatch '^\d+\.\d+$') {
    throw "VERSION must contain a major.minor feature version such as 1.0. Found: $featureVersion"
}

if (-not $PSBoundParameters.ContainsKey('BuildNumber')) {
    if ($env:CDS_BUILD_NUMBER) {
        $BuildNumber = [int]$env:CDS_BUILD_NUMBER
    } elseif ($env:GITHUB_RUN_NUMBER) {
        $BuildNumber = [int]$env:GITHUB_RUN_NUMBER
    } else {
        $BuildNumber = 0
    }
}

if ($BuildNumber -lt 0) {
    throw 'Build number must be zero or a positive integer.'
}

$official = $BuildNumber -gt 0
$version = if ($official) { "$featureVersion.$BuildNumber" } else { "$featureVersion.0-dev" }

[pscustomobject]@{
    FeatureVersion = $featureVersion
    BuildNumber    = $BuildNumber
    Version        = $version
    Tag            = "v$version"
    Official       = $official
}
