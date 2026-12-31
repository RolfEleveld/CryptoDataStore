@{
    RootModule = 'CryptoDataStore.psm1'
    ModuleVersion = '0.1.0'
    GUID = '8c3d2f1a-6b47-4e90-9c2a-1f7d5b8e4a21'
    Author = 'Rolf Eleveld'
    CompanyName = 'BaJoMeRo'
    Copyright = '(c) 2021-2026 Rolf Eleveld. MIT License.'
    Description = 'PowerShell components for CryptoDataStore seal, share, recover, and open.'
    PowerShellVersion = '7.0'
    FunctionsToExport = @(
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
    CmdletsToExport = @()
    VariablesToExport = @()
    AliasesToExport = @()
}
