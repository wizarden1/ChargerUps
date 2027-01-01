---
document type: cmdlet
external help file: ChargerUps.PowerShell.dll-Help.xml
HelpUri: ''
Locale: en-US
Module Name: ChargerUps
PlatyPS schema version: 2024-05-01
title: Disconnect-CucDevice
---

# Disconnect-CucDevice

## SYNOPSIS

Closes the line to a unit and frees its port.

## SYNTAX

### __AllParameterSets

```
Disconnect-CucDevice [-Device <CucDevice>] [<CommonParameters>]
```

## DESCRIPTION

The SBP-001 goes back to UART and its LED turns green: the programmer is free.

With nothing connected the cmdlet does nothing, so it fits a finally block. Remove-Module and the end of the session disconnect every unit too.

## EXAMPLES

### Example 1: The last unit connected

```powershell
Disconnect-CucDevice
```

The unit connected before it becomes the default again.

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

## NOTES

## RELATED LINKS
