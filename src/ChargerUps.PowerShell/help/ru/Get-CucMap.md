---
document type: cmdlet
external help file: ChargerUps.PowerShell.dll-Help.xml
HelpUri: ''
Locale: ru
Module Name: ChargerUps
PlatyPS schema version: 2024-05-01
title: Get-CucMap
---

# Get-CucMap

## SYNOPSIS

Показывает карты устройств и модели в каждой из них.

## SYNTAX

### __AllParameterSets

```
Get-CucMap [[-Name] <string[]>] [<CommonParameters>]
```

## DESCRIPTION

Карта описывает один вид блоков: регистры, диапазоны, правила и модели. Имя карты нужно для Connect-CucDevice.

Карты — это файлы *.map.json в папке data\maps модуля. Своя карта, положенная туда, тоже появится в списке.

## EXAMPLES

### Пример 1: В какой карте есть модель

```powershell
Get-CucMap | Where-Object Models -contains 'NPB-1700-48'
```

Name — то, что принимает Connect-CucDevice.

## PARAMETERS

### -Name

Имена карт, можно с масками. Без параметра — все карты.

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

Команда поддерживает общие параметры: -Debug, -ErrorAction, -ErrorVariable, -InformationAction,
-InformationVariable, -OutBuffer, -OutVariable, -PipelineVariable, -ProgressAction, -Verbose,
-WarningAction и -WarningVariable. Подробнее — в
[about_CommonParameters](https://go.microsoft.com/fwlink/?LinkID=113216).

## INPUTS

### System.String[]

Имена карт.

## OUTPUTS

### ChargerUps.ModbusMap.Map.MapInfo

Объект на карту: Name, Family, Buses, Models, Languages и Path.

## NOTES

## RELATED LINKS
