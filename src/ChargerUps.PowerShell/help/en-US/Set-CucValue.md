---
document type: cmdlet
external help file: ChargerUps.PowerShell.dll-Help.xml
HelpUri: ''
Locale: en-US
Module Name: ChargerUps
PlatyPS schema version: 2024-05-01
title: Set-CucValue
---

# Set-CucValue

## SYNOPSIS

Changes settings of the unit.

## SYNTAX

### __AllParameterSets

```
Set-CucValue [-Name] <string> [-Value] <Object> [-Force] [-Device <CucDevice>] [-WhatIf] [-Confirm]
 [<CommonParameters>]
```

## DESCRIPTION

Every value is checked against the range of the model and the rules of the map before anything is written, and read back afterwards. Values that come down the pipeline are one change: the rules see them together, so the charge and float voltages can be lowered at once.

The cmdlet asks before it writes. -WhatIf only shows the changes, -Confirm:$false answers yes for a script.

No backup is made: save one with Export-CucProfile. Commands such as OPERATION go through Invoke-CucCommand.

## EXAMPLES

### Example 1: See the change without making it

```powershell
Set-CucValue CURVE_CC 5 -WhatIf
```

Shows the current and the new value, writes nothing.

### Example 2: Several settings at once

```powershell
Import-Csv curve.csv | Set-CucValue -Confirm:$false
```

The file has the columns Name and Value.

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

### -Force

Writes past the ranges and rules of the map. What they object to comes as warnings.

```yaml
Type: System.Management.Automation.SwitchParameter
DefaultValue: ''
SupportsWildcards: false
Aliases: []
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

### -Name

The name of a setting. Tab offers the settings of the connected unit.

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
  ValueFromPipelineByPropertyName: true
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Value

A number, or a value name such as on or 3stage. A number given as text may have this computer's decimal separator.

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
  ValueFromPipelineByPropertyName: true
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

### System.String

Name, from a property of the input object.

### System.Object

Value, from a property of the input object.

### ChargerUps.PowerShell.Devices.CucDevice

A unit from Connect-CucDevice.

## OUTPUTS

### ChargerUps.PowerShell.Values.CucWrite

One object per parameter: Name, Before, After, Status and Message.

## NOTES

## RELATED LINKS
