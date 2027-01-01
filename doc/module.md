# The PowerShell module

The module does from scripts what the window does, through the same checks: the model's ranges, the map's rules, a backup before a profile is written. It needs PowerShell 7.6 or later; Windows PowerShell 5.1 cannot load it.

## Getting it

Take `ChargerUps-PowerShell-….zip` from the newest `module-v…` on the [Releases](https://github.com/wizarden1/ChargerUps/releases) page and unpack it into one of the folders in `$env:PSModulePath`; pwsh then finds the module by name. Windows marks what comes from the internet, and pwsh will not load a marked file, so unblock the zip first:

```powershell
Unblock-File .\ChargerUps-PowerShell-*.zip
Expand-Archive .\ChargerUps-PowerShell-*.zip ($env:PSModulePath -split ';')[0]
Import-Module ChargerUps
```

Or build it: `tools\publish-module.cmd` puts the whole module into `bin\module\ChargerUps\`, and it can be imported from there.

```powershell
Import-Module .\bin\module\ChargerUps
```

## The first try

No hardware needed: the unit here is simulated. With a real one, give its COM port instead of `-Simulate`.

```powershell
Connect-CucDevice drs -Simulate DRS-480-48
Get-CucValue CURVE_*
Set-CucValue CURVE_CC 5 -WhatIf
Disconnect-CucDevice
```

`Tab` completes maps, COM ports, models, and the names and values of the connected unit. It never reads from the unit.

## The cmdlets

- `Get-CucMap` — the device maps and the models they cover
- `Connect-CucDevice`, `Disconnect-CucDevice` — the line to a unit
- `Get-CucDeviceInfo` — the unit's passport
- `Get-CucValue` — settings and other parameters
- `Get-CucSample` — live readings, once or at an interval
- `Set-CucValue` — changes settings
- `Invoke-CucCommand` — runs a command such as `OPERATION off`
- `Export-CucProfile`, `Import-CucProfile` — a profile from the unit and into it

The help is in the module, in English and Russian:

```powershell
Get-Help Set-CucValue -Full
Get-Help about_ChargerUps
```

## Writing from a script

`Set-CucValue`, `Invoke-CucCommand` and `Import-CucProfile` ask before they write. A script that runs unattended adds `-Confirm:$false`; `-WhatIf` shows the changes and writes nothing.

Only `Import-CucProfile` makes a backup. Before anything else writes, save one with `Export-CucProfile`.
