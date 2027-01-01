---
document type: cmdlet
external help file: ChargerUps.PowerShell.dll-Help.xml
HelpUri: ''
Locale: ru
Module Name: ChargerUps
PlatyPS schema version: 2024-05-01
title: Export-CucProfile
---

# Export-CucProfile

## SYNOPSIS

Сохраняет все настройки блока в файл профиля.

## SYNTAX

### __AllParameterSets

```
Export-CucProfile [-Path] <string> [-ProfileName <string>] [-Device <CucDevice>] [-WhatIf]
 [-Confirm] [<CommonParameters>]
```

## DESCRIPTION

В файле настройки и паспорт блока, как в бэкапе программы. Его открывает программа, а Import-CucProfile записывает обратно. Файл, который уже есть, заменяется.

## EXAMPLES

### Пример 1: Бэкап с датой

```powershell
Export-CucProfile "drs-$(Get-Date -Format yyyyMMdd).json"
```

Стоит сделать перед первым Set-CucValue.

## PARAMETERS

### -Confirm

Спрашивает перед действием. С -Confirm:$false не спрашивает.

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

### -Path

Файл для записи. Относительный путь считается от текущей папки.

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

### -ProfileName

Имя внутри файла. Без параметра — модель и время.

```yaml
Type: System.String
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

### -WhatIf

Показывает, что произошло бы. Ничего не пишется.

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
