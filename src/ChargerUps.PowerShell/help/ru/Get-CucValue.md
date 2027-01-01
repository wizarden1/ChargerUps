---
document type: cmdlet
external help file: ChargerUps.PowerShell.dll-Help.xml
HelpUri: ''
Locale: ru
Module Name: ChargerUps
PlatyPS schema version: 2024-05-01
title: Get-CucValue
---

# Get-CucValue

## SYNOPSIS

Читает настройки и другие параметры блока.

## SYNTAX

### __AllParameterSets

```
Get-CucValue [[-Name] <string[]>] [-Device <CucDevice>] [<CommonParameters>]
```

## DESCRIPTION

Без -Name — все настройки. С -Name — параметры любого вида: настройки, команды, текущие показания, паспорт.

Число приходит числом, поэтому вывод можно сравнивать, сортировать и выгружать. Имя, которого у блока нет, даёт отдельную ошибку, остальное читается.

## EXAMPLES

### Пример 1: Кривая заряда

```powershell
Get-CucValue CURVE_*
```

Всё, что блок хранит о кривой заряда.

### Пример 2: Одно число

```powershell
(Get-CucValue CURVE_CV).Value
```

Напряжение заряда числом, его можно сразу сравнивать.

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

### -Name

Имена параметров, можно с масками. Tab предлагает имена подключённого блока.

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

Команда поддерживает общие параметры: -Debug, -ErrorAction, -ErrorVariable, -InformationAction,
-InformationVariable, -OutBuffer, -OutVariable, -PipelineVariable, -ProgressAction, -Verbose,
-WarningAction и -WarningVariable. Подробнее — в
[about_CommonParameters](https://go.microsoft.com/fwlink/?LinkID=113216).

## INPUTS

### ChargerUps.PowerShell.Devices.CucDevice

Блок от Connect-CucDevice.

## OUTPUTS

### ChargerUps.PowerShell.Values.CucValue

Объект на параметр: Name и Value.

## NOTES

## RELATED LINKS
