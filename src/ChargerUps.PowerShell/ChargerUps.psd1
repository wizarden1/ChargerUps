@{
    RootModule           = 'ChargerUps.PowerShell.dll'
    # This and Prerelease below are written by tools\stamp-module.ps1, from the git tags
    ModuleVersion        = '0.0.0'
    GUID                 = '9287e52d-b8b9-4fea-9c1a-59d914b36809'
    Author               = 'Dennis Ananyin'
    Copyright            = '(c) 2026 Dennis Ananyin. MIT License.'
    Description          = 'Configure MEAN WELL DRS units over RS485 Modbus and NPB chargers over CAN through the SBP-001 programmer.'
    PowerShellVersion    = '7.6'
    CompatiblePSEditions = @('Core')
    FormatsToProcess     = @('ChargerUps.format.ps1xml')
    # Each new cmdlet goes here too: the module tests compare this list with the cmdlets in the dll
    CmdletsToExport      = @(
        'Get-CucMap'
        'Connect-CucDevice'
        'Disconnect-CucDevice'
        'Get-CucDeviceInfo'
        'Get-CucValue'
        'Get-CucSample'
        'Set-CucValue'
        'Invoke-CucCommand'
        'Export-CucProfile'
        'Import-CucProfile'
    )
    FunctionsToExport    = @()
    AliasesToExport      = @()
    VariablesToExport    = @()
    PrivateData          = @{
        PSData = @{
            Prerelease = 'local'
            Tags       = @('MEANWELL', 'DRS', 'NPB', 'Modbus', 'CAN', 'Charger', 'UPS')
        }
    }
}
