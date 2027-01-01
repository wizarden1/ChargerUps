---
document type: cmdlet
external help file: ChargerUps.PowerShell.dll-Help.xml
HelpUri: ''
Locale: en-US
Module Name: ChargerUps
PlatyPS schema version: 2024-05-01
title: Get-CucMap
---

# Get-CucMap

## SYNOPSIS

Lists the device maps and the models each one covers.

## SYNTAX

### __AllParameterSets

```
Get-CucMap [[-Name] <string[]>] [<CommonParameters>]
```

## DESCRIPTION

A map describes one kind of unit: its registers, ranges, rules and models. Connect-CucDevice takes the name of a map.

Maps are the *.map.json files in the module's data\maps folder. A map of your own put there is listed too.

## EXAMPLES

### Example 1: Which map covers a model

```powershell
Get-CucMap | Where-Object Models -contains 'NPB-1700-48'
```

Name is what Connect-CucDevice takes.

## PARAMETERS

### -Name

Names of maps, wildcards allowed. Without it, every map.

```yaml
Type: System.String[]
DefaultValue: ''
SupportsWildcards: true
Aliases: []
ParameterSets:
- Name: (All)
  Position: 0
  IsRequired: false
  ValueFromPipeline: true
  ValueFromPipelineByPropertyName: true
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

### System.String[]

Names of maps.

## OUTPUTS

### ChargerUps.ModbusMap.Map.MapInfo

One object per map: Name, Family, Buses, Models, Languages and Path.

## NOTES

## RELATED LINKS
