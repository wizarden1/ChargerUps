---
document type: cmdlet
external help file: ChargerUps.PowerShell.dll-Help.xml
HelpUri: ''
Locale: ru
Module Name: ChargerUps
PlatyPS schema version: 2024-05-01
title: Disconnect-CucDevice
---

# Disconnect-CucDevice

## SYNOPSIS

Закрывает линию к блоку и освобождает порт.

## SYNTAX

### __AllParameterSets

```
Disconnect-CucDevice [-Device <CucDevice>] [<CommonParameters>]
```

## DESCRIPTION

SBP-001 возвращается в UART, его светодиод становится зелёным: программатор свободен.

Если ничего не подключено, команда ничего не делает, поэтому подходит для блока finally. Remove-Module и конец сеанса тоже отключают все блоки.

## EXAMPLES

### Пример 1: Последний подключённый блок

```powershell
Disconnect-CucDevice
```

Блоком по умолчанию снова станет подключённый перед ним.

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

## NOTES

## RELATED LINKS
