---
document type: cmdlet
external help file: ChargerUps.PowerShell.dll-Help.xml
HelpUri: ''
Locale: en-US
Module Name: ChargerUps
PlatyPS schema version: 2024-05-01
title: Get-CucDeviceInfo
---

# Get-CucDeviceInfo

## SYNOPSIS

Reads the unit's passport: manufacturer, model, serial number, firmware.

## SYNTAX

### __AllParameterSets

```
Get-CucDeviceInfo [-Device <CucDevice>] [<CommonParameters>]
```

## DESCRIPTION

Returns one object: the model and the address, then every identification parameter under its name in the map.

## EXAMPLES

### Example 1: The serial number

```powershell
(Get-CucDeviceInfo).MFR_SERIAL
```

Every other property is read the same way.

## PARAMETERS

### -Device

The unit to work with, as Connect-CucDevice returned it. Without it, the last unit connected in this session.

```yaml
Type: ChargerUps.PowerShell.Devices.CucDevice
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: true
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### CommonParameters

This cmdlet supports the common parameters: -Debug, -ErrorAction, -ErrorVariable,
-InformationAction, -InformationVariable, -OutBuffer, -OutVariable, -PipelineVariable,
-ProgressAction, -Verbose, -WarningAction, and -WarningVariable. For more information, see
[about_CommonParameters](https://go.microsoft.com/fwlink/?LinkID=113216).

## INPUTS

### ChargerUps.PowerShell.Devices.CucDevice

A unit from Connect-CucDevice.

## OUTPUTS

### System.Management.Automation.PSObject

The passport. Its properties depend on the map.

## NOTES

## RELATED LINKS
