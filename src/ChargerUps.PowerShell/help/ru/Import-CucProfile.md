---
document type: cmdlet
external help file: ChargerUps.PowerShell.dll-Help.xml
HelpUri: ''
Locale: ru
Module Name: ChargerUps
PlatyPS schema version: 2024-05-01
title: Import-CucProfile
---

# Import-CucProfile

## SYNOPSIS

Записывает профиль в блок, сначала сделав бэкап.

## SYNTAX

### __AllParameterSets

```
Import-CucProfile [-Path] <string> [-Name <string[]>] [-Force] [-NoBackup] [-BackupPath <string>]
 [-Device <CucDevice>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

## DESCRIPTION

Профиль проверяется по диапазонам модели и правилам карты, настройки блока сохраняются в бэкап, отличия записываются и читаются обратно. Меняются только параметры из файла.

Перед записью команда спрашивает. -WhatIf только показывает изменения, -Confirm:$false отвечает «да» за скрипт.

Файл из папки бэкапов — это откат: он записывается без нового бэкапа.

## EXAMPLES

### Пример 1: Что изменит профиль

```powershell
Import-CucProfile lto-20s.json -WhatIf
```

Показывает все отличия, ничего не пишет.

### Пример 2: Только напряжения заряда

```powershell
Import-CucProfile lto-20s.json -Name CURVE_CV, CURVE_FV
```

Остальные значения профиля не пишутся.

## PARAMETERS

### -BackupPath

Папка для бэкапа, по умолчанию Documents\ChargerUps\backups.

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

### -Force

Пишет, не глядя на диапазоны и правила карты, и продолжает после неудачной записи.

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

Только эти параметры профиля. Остальные останутся в блоке как есть.

```yaml
Type: System.String[]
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

### -NoBackup

Пишет без бэкапа.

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

### -Path

Файл профиля. Относительный путь считается от текущей папки.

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

### ChargerUps.PowerShell.Values.CucWrite

Объект на параметр: Name, Before, After, Status и Message.

## NOTES

## RELATED LINKS
