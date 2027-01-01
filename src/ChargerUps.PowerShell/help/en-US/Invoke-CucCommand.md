---
document type: cmdlet
external help file: ChargerUps.PowerShell.dll-Help.xml
HelpUri: ''
Locale: en-US
Module Name: ChargerUps
PlatyPS schema version: 2024-05-01
title: Invoke-CucCommand
---

# Invoke-CucCommand

## SYNOPSIS

Runs a command on the unit, such as switching its output off.

## SYNTAX

### __AllParameterSets

```
Invoke-CucCommand [-Name] <string> [-Value] <Object> [-Device <CucDevice>] [-WhatIf] [-Confirm]
 [<CommonParameters>]
```

## DESCRIPTION

A command acts at once and is not a setting: no profile keeps it. The range of the model is checked, and the cmdlet asks first, as Set-CucValue does.

OPERATION off takes down everything the unit feeds.

## EXAMPLES

### Example 1: Switch the output off

```powershell
Invoke-CucCommand OPERATION off
```

Asks first. Invoke-CucCommand OPERATION on brings the output back.

## PARAMETERS

### -Confirm

Asks before the action. -Confirm:$false does not ask.

```yaml
Type: System.Management.Automation.SwitchParameter
DefaultValue: ''
SupportsWildcards: false
Aliases:
- cf
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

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

The name of a command. Tab offers the commands of the connected unit.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: 0
  IsRequired: true
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Value

A number, or a value name such as on or off.

```yaml
Type: System.Object
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: 1
  IsRequired: true
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -WhatIf

Shows what would happen. Nothing is written.

```yaml
Type: System.Management.Automation.SwitchParameter
DefaultValue: ''
SupportsWildcards: false
Aliases:
- wi
ParameterSets:
- Name: (All)
  Position: Named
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

### ChargerUps.PowerShell.Values.CucWrite

One object per parameter: Name, Before, After, Status and Message.

## NOTES

## RELATED LINKS
