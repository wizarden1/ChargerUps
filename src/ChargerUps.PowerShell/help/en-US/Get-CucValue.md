---
document type: cmdlet
external help file: ChargerUps.PowerShell.dll-Help.xml
HelpUri: ''
Locale: en-US
Module Name: ChargerUps
PlatyPS schema version: 2024-05-01
title: Get-CucValue
---

# Get-CucValue

## SYNOPSIS

Reads settings and other parameters from the unit.

## SYNTAX

### __AllParameterSets

```
Get-CucValue [[-Name] <string[]>] [-Device <CucDevice>] [<CommonParameters>]
```

## DESCRIPTION

Without -Name, every setting. With -Name, parameters of any kind: settings, commands, live values, the passport.

A number comes as a number, so the output can be compared, sorted and exported. A name the unit does not have is an error of its own; the rest are read.

## EXAMPLES

### Example 1: The charge curve

```powershell
Get-CucValue CURVE_*
```

Everything the unit keeps about its charge curve.

### Example 2: One number

```powershell
(Get-CucValue CURVE_CV).Value
```

The charge voltage as a number, ready for a comparison.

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

### -Name

Parameter names, wildcards allowed. Tab offers the names of the connected unit.

```yaml
Type: System.String[]
DefaultValue: ''
SupportsWildcards: true
Aliases: []
ParameterSets:
- Name: (All)
  Position: 0
  IsRequired: false
  ValueFromPipeline: false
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

### ChargerUps.PowerShell.Values.CucValue

One object per parameter: Name and Value.

## NOTES

## RELATED LINKS
