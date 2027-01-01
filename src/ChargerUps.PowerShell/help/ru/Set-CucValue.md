---
document type: cmdlet
external help file: ChargerUps.PowerShell.dll-Help.xml
HelpUri: ''
Locale: ru
Module Name: ChargerUps
PlatyPS schema version: 2024-05-01
title: Set-CucValue
---

# Set-CucValue

## SYNOPSIS

Меняет настройки блока.

## SYNTAX

### __AllParameterSets

```
Set-CucValue [-Name] <string> [-Value] <Object> [-Force] [-Device <CucDevice>] [-WhatIf] [-Confirm]
 [<CommonParameters>]
```

## DESCRIPTION

До записи каждое значение проверяется по диапазону модели и правилам карты, после записи читается обратно. Всё, что пришло по конвейеру, — одно изменение: правила видят значения вместе, поэтому напряжения заряда и подзаряда можно понизить разом.

Перед записью команда спрашивает. -WhatIf только показывает изменения, -Confirm:$false отвечает «да» за скрипт.

Бэкап не делается: сохрани его через Export-CucProfile. Команды вроде OPERATION выполняет Invoke-CucCommand.

## EXAMPLES

### Пример 1: Посмотреть изменение, не делая его

```powershell
Set-CucValue CURVE_CC 5 -WhatIf
```

Показывает текущее и новое значение, ничего не пишет.

### Пример 2: Несколько настроек сразу

```powershell
Import-Csv curve.csv | Set-CucValue -Confirm:$false
```

В файле столбцы Name и Value.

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

### -Force

Пишет, не глядя на диапазоны и правила карты. Их возражения выводятся предупреждениями.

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

Имя настройки. Tab предлагает настройки подключённого блока.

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

Число или имя значения, например on или 3stage. Число, заданное текстом, может быть с десятичным разделителем этого компьютера.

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

### System.String

Name, из свойства входного объекта.

### System.Object

Value, из свойства входного объекта.

### ChargerUps.PowerShell.Devices.CucDevice

Блок от Connect-CucDevice.

## OUTPUTS

### ChargerUps.PowerShell.Values.CucWrite

Объект на параметр: Name, Before, After, Status и Message.

## NOTES

## RELATED LINKS
