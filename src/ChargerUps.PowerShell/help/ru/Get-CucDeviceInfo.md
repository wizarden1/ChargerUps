---
document type: cmdlet
external help file: ChargerUps.PowerShell.dll-Help.xml
HelpUri: ''
Locale: ru
Module Name: ChargerUps
PlatyPS schema version: 2024-05-01
title: Get-CucDeviceInfo
---

# Get-CucDeviceInfo

## SYNOPSIS

Читает паспорт блока: производитель, модель, серийный номер, прошивка.

## SYNTAX

### __AllParameterSets

```
Get-CucDeviceInfo [-Device <CucDevice>] [<CommonParameters>]
```

## DESCRIPTION

Возвращает один объект: модель и адрес, затем все параметры паспорта под именами из карты.

## EXAMPLES

### Пример 1: Серийный номер

```powershell
(Get-CucDeviceInfo).MFR_SERIAL
```

Остальные свойства читаются так же.

## PARAMETERS

### -Device

Блок, с которым работать: его возвращает Connect-CucDevice. Без параметра — последний подключённый в этом сеансе.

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

Команда поддерживает общие параметры: -Debug, -ErrorAction, -ErrorVariable, -InformationAction,
-InformationVariable, -OutBuffer, -OutVariable, -PipelineVariable, -ProgressAction, -Verbose,
-WarningAction и -WarningVariable. Подробнее — в
[about_CommonParameters](https://go.microsoft.com/fwlink/?LinkID=113216).

## INPUTS

### ChargerUps.PowerShell.Devices.CucDevice

Блок от Connect-CucDevice.

## OUTPUTS

### System.Management.Automation.PSObject

Паспорт. Набор свойств зависит от карты.

## NOTES

## RELATED LINKS
