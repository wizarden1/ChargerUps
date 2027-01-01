---
document type: cmdlet
external help file: ChargerUps.PowerShell.dll-Help.xml
HelpUri: ''
Locale: en-US
Module Name: ChargerUps
PlatyPS schema version: 2024-05-01
title: Get-CucSample
---

# Get-CucSample

## SYNOPSIS

Takes live readings, once or at an interval.

## SYNTAX

### Count (Default)

```
Get-CucSample [[-Name] <string[]>] [-SampleInterval <double>] [-MaxSamples <long>]
 [-Device <CucDevice>] [<CommonParameters>]
```

### Continuous

```
Get-CucSample [[-Name] <string[]>] -Continuous [-SampleInterval <double>] [-Device <CucDevice>]
 [<CommonParameters>]
```

## DESCRIPTION

Works as Get-Counter does: one object per sample, with its time and a property per reading. Without -Name, the readings the map suggests watching. A flag register comes as its raised flags joined by commas.

An error, a lost link included, stops the sampling.

## EXAMPLES

### Example 1: How the unit is doing now

```powershell
Get-CucSample
```

One sample of what the map suggests watching.

### Example 2: An hour of the battery into a file

```powershell
Get-CucSample READ_VBAT, READ_IBAT -SampleInterval 5 -MaxSamples 720 | Export-Csv battery.csv
```

A row every five seconds. Rows are written as they come, so the file is good even when stopped early.

## PARAMETERS

### -Continuous

Takes samples until Ctrl+C.

```yaml
Type: System.Management.Automation.SwitchParameter
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Continuous
  Position: Named
  IsRequired: true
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

### -MaxSamples

How many samples to take, 1 by default.

```yaml
Type: System.Int64
DefaultValue: 1
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Count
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

Live values or flag registers, wildcards allowed. Tab offers the names of the connected unit.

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

### -SampleInterval

Seconds from the start of one sample to the start of the next, 1 by default. When a read takes longer, the next one follows at once.

```yaml
Type: System.Double
DefaultValue: 1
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

One object per sample: Time, then a property per reading.

## NOTES

## RELATED LINKS
