$candidates = @(
    (Join-Path $PSScriptRoot 'lib\CryptoDataStore.Core.dll'),
    (Join-Path $PSScriptRoot '..\..\src\CryptoDataStore.Core\bin\Release\net10.0\CryptoDataStore.Core.dll')
)
$lib = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $lib) {
    throw "CryptoDataStore.Core.dll was not found. Build src\CryptoDataStore.Core first."
}

Get-ChildItem (Split-Path $lib) -Filter *.dll | ForEach-Object {
    try { Add-Type -Path $_.FullName } catch { }
}
Add-Type -Path $lib

function New-CdsPayload {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string[]]$Path,
        [switch]$Compress
    )

    $files = foreach ($item in $Path) {
        [CryptoDataStore.Core.CdsFileEntry]@{
            Name = [IO.Path]::GetFileName($item)
            Bytes = [IO.File]::ReadAllBytes((Resolve-Path $item))
        }
    }
    [CryptoDataStore.Core.Payload]::Pack($files, [bool]$Compress)
}

function Protect-CdsObject {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][byte[]]$Payload,
        [switch]$PasswordMode,
        [switch]$Compress,
        [switch]$DocumentBound
    )

    $containerId = [byte[]]::new(16)
    $dataKey = [byte[]]::new(32)
    $nonce = [byte[]]::new(12)
    [System.Security.Cryptography.RandomNumberGenerator]::Fill($containerId)
    [System.Security.Cryptography.RandomNumberGenerator]::Fill($dataKey)
    [System.Security.Cryptography.RandomNumberGenerator]::Fill($nonce)
    [CryptoDataStore.Core.Seal]::Protect($Payload, $dataKey, $containerId, $nonce, [bool]$PasswordMode, [bool]$Compress, [bool]$DocumentBound)
}

function Split-CdsKeyMaterial {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][byte[]]$KeyMaterial,
        [int]$Threshold = 2,
        [int]$Count = 3
    )

    [CryptoDataStore.Core.Shamir]::Split($KeyMaterial, $Threshold, $Count)
}

function Export-CdsShare {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][byte[]]$ContainerId,
        [Parameter(Mandatory)]$Share,
        [int]$Threshold = 2,
        [int]$Count = 3,
        [switch]$PasswordMode,
        [switch]$DocumentBound,
        [Parameter(Mandatory)][string]$OutputDirectory
    )

    $file = [CryptoDataStore.Core.KeyShare]::Create($ContainerId, [bool]$PasswordMode, [bool]$DocumentBound, [byte]$Threshold, [byte]$Count, [byte]$Share.Index, [byte[]]$Share.Payload)
    $path = Join-Path $OutputDirectory ([CryptoDataStore.Core.KeyShare]::FileName($ContainerId, [byte]$Share.Index))
    [IO.File]::WriteAllBytes($path, $file.Bytes)
    $path
}

function ConvertTo-CdsQrShare {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$SharePath,
        [Parameter(Mandatory)][string]$OutputPath
    )

    [CryptoDataStore.Core.QrCodec]::WriteShare([IO.File]::ReadAllBytes((Resolve-Path $SharePath)), $OutputPath)
    $OutputPath
}

function ConvertFrom-CdsQrShare {
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$QrPath)

    [CryptoDataStore.Core.QrCodec]::ReadShare((Resolve-Path $QrPath))
}

function Protect-CdsDocumentBinding {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][byte[]]$KeyMaterial,
        [Parameter(Mandatory)][byte[]]$ContainerId,
        [Parameter(Mandatory)][string]$DocumentPath
    )

    $hash = [CryptoDataStore.Core.DocumentBind]::HashDocument([IO.File]::ReadAllBytes((Resolve-Path $DocumentPath)))
    [CryptoDataStore.Core.DocumentBind]::Mask($KeyMaterial, $ContainerId, $hash)
}

function Hide-CdsShare {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$SharePath,
        [Parameter(Mandatory)][string]$CarrierPath,
        [Parameter(Mandatory)][string]$OutputPath
    )

    [CryptoDataStore.Core.Stego]::Hide([IO.File]::ReadAllBytes((Resolve-Path $SharePath)), (Resolve-Path $CarrierPath), $OutputPath)
    $OutputPath
}

function Find-CdsShare {
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Path)

    [CryptoDataStore.Core.Stego]::Find((Resolve-Path $Path))
}

function Get-CdsKeyMaterial {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string[]]$SharePath,
        [int]$Threshold = 2
    )

    $shares = foreach ($path in $SharePath | Select-Object -First $Threshold) {
        $resolved = Resolve-Path $path
        $bytes = if ($resolved.Path.EndsWith('.png')) {
            [CryptoDataStore.Core.QrCodec]::ReadShare($resolved)
        } else {
            [IO.File]::ReadAllBytes($resolved)
        }
        $parsed = [CryptoDataStore.Core.KeyShare]::Parse($bytes)
        [CryptoDataStore.Core.CdsShare]@{ Index = $parsed.Index; Payload = $parsed.Payload }
    }
    [CryptoDataStore.Core.Shamir]::Combine($shares)
}

function Split-CdsSealedObject {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][byte[]]$SealedBytes,
        [Parameter(Mandatory)][byte[]]$ContainerId,
        [int]$Count = 4
    )

    [CryptoDataStore.Core.Volumes]::Split($SealedBytes, $ContainerId, $Count)
}

function New-CdsRecoverySet {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Directory,
        [Parameter(Mandatory)]$Volumes,
        [int]$SurviveLossCount = 1
    )

    [CryptoDataStore.Core.Par2]::Create((Resolve-Path $Directory), $Volumes, $SurviveLossCount)
}

function Repair-CdsSurvivalSet {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Directory,
        [Parameter(Mandatory)][string[]]$VolumeName,
        [Parameter(Mandatory)][string[]]$RecoveryName
    )

    [CryptoDataStore.Core.Par2]::Repair((Resolve-Path $Directory), $VolumeName, $RecoveryName)
}

function Unprotect-CdsObject {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][byte[]]$SealedBytes,
        [Parameter(Mandatory)][byte[]]$DataKey
    )

    [CryptoDataStore.Core.Seal]::Unprotect($SealedBytes, $DataKey)
}

function Update-CdsLedger {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$LedgerPath,
        [Parameter(Mandatory)][string]$ManifestPath,
        [string[]]$SharePath
    )

    $manifest = Get-Content -Raw -Path $ManifestPath | ConvertFrom-Json
    $ledger = if (Test-Path $LedgerPath) {
        Get-Content -Raw -Path $LedgerPath | ConvertFrom-Json
    } else {
        [pscustomobject]@{ containers = @() }
    }

    $record = [ordered]@{
        container_id = $manifest.container_id
        created_at = [DateTime]::UtcNow.ToString('o')
        format_version = 1
        algorithm_id = 1
        recovery_id = 1
        share_scheme_id = 1
        password_required = [bool]$manifest.password_required
        document_bound = [bool]$manifest.document_bound
        share_threshold = [int]$manifest.share_threshold
        share_count = [int]$manifest.share_count
        sealed_sha256 = $manifest.sealed_sha256
        survive_loss_count = [int]$manifest.survive_loss_count
        manifest_locations = @($ManifestPath)
        volume_locations = @{}
        share_locations = @{}
        tool_version = (Import-PowerShellDataFile (Join-Path $PSScriptRoot 'CryptoDataStore.psd1')).ModuleVersion
    }

    $releasePath = Join-Path (Split-Path (Split-Path $PSScriptRoot)) 'RELEASE.json'
    if (Test-Path $releasePath) {
        $release = Get-Content -Raw -Path $releasePath | ConvertFrom-Json
        $record.tool_version = $release.version
        $record.tool_tag = $release.tag
        $record.tool_commit = $release.commit
    }

    foreach ($volume in $manifest.data_volumes) {
        $record.volume_locations[$volume.name] = @((Join-Path (Split-Path $ManifestPath) $volume.name))
    }
    foreach ($share in $SharePath) {
        $record.share_locations[[IO.Path]::GetFileName($share)] = @($share)
    }

    $ledger.containers = @($ledger.containers | Where-Object { $_.container_id -ne $manifest.container_id }) + @([pscustomobject]$record)
    $ledger | ConvertTo-Json -Depth 6 | Set-Content -Path $LedgerPath -Encoding utf8
    $LedgerPath
}

function Protect-CdsArchive {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string[]]$Path,
        [Parameter(Mandatory)][string]$OutputDirectory,
        [int]$ShareThreshold = 2,
        [int]$ShareCount = 3,
        [string]$Password,
        [string]$DocumentPath,
        [switch]$Compress,
        [int]$DataVolumeCount = 4,
        [int]$SurviveLossCount = 1,
        [string[]]$ShareLabel
    )

    [CryptoDataStore.Core.Archive]::Protect(
        $Path,
        $OutputDirectory,
        $ShareThreshold,
        $ShareCount,
        $Password,
        $DocumentPath,
        [bool]$Compress,
        $DataVolumeCount,
        $SurviveLossCount,
        $ShareLabel
    )
}

function Unprotect-CdsArchive {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$ManifestPath,
        [Parameter(Mandatory)][string[]]$SharePath,
        [Parameter(Mandatory)][string]$OutputDirectory,
        [string]$Password,
        [string]$DocumentPath
    )

    [CryptoDataStore.Core.Archive]::Unprotect($ManifestPath, $SharePath, $OutputDirectory, $Password, $DocumentPath)
}

Export-ModuleMember -Function @(
    'New-CdsPayload',
    'Protect-CdsObject',
    'Split-CdsKeyMaterial',
    'Export-CdsShare',
    'ConvertTo-CdsQrShare',
    'ConvertFrom-CdsQrShare',
    'Protect-CdsDocumentBinding',
    'Hide-CdsShare',
    'Find-CdsShare',
    'Get-CdsKeyMaterial',
    'Split-CdsSealedObject',
    'New-CdsRecoverySet',
    'Repair-CdsSurvivalSet',
    'Unprotect-CdsObject',
    'Update-CdsLedger',
    'Protect-CdsArchive',
    'Unprotect-CdsArchive'
)
