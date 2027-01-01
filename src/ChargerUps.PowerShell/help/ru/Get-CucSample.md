---
document type: cmdlet
external help file: ChargerUps.PowerShell.dll-Help.xml
HelpUri: ''
Locale: ru
Module Name: ChargerUps
PlatyPS schema version: 2024-05-01
title: Get-CucSample
---

# Get-CucSample

## SYNOPSIS

Снимает текущие показания, один раз или с интервалом.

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

Работает как Get-Counter: объект на замер, в нём время и свойство на каждое показание. Без -Name — показания, которые советует карта. Регистр флагов приходит списком поднятых флагов через запятую.

Любая ошибка, в том числе потеря связи, останавливает замеры.

## EXAMPLES

### Пример 1: Что с блоком сейчас

```powershell
Get-CucSample
```

Один замер того, что советует карта.

### Пример 2: Час работы батареи в файл

```powershell
Get-CucSample READ_VBAT, READ_IBAT -SampleInterval 5 -MaxSamples 720 | Export-Csv battery.csv
```

Строка каждые пять секунд. Строки пишутся по мере замеров, поэтому файл годен, даже если остановить раньше.

## PARAMETERS

### -Continuous

Снимает замеры до Ctrl+C.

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

### -MaxSamples

Сколько замеров снять, по умолчанию 1.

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

Показания или регистры флагов, можно с масками. Tab предлагает имена подключённого блока.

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

Секунды от начала одного замера до начала следующего, по умолчанию 1. Если чтение идёт дольше, следующий замер начинается сразу.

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

Команда поддерживает общие параметры: -Debug, -ErrorAction, -ErrorVariable, -InformationAction,
-InformationVariable, -OutBuffer, -OutVariable, -PipelineVariable, -ProgressAction, -Verbose,
-WarningAction и -WarningVariable. Подробнее — в
[about_CommonParameters](https://go.microsoft.com/fwlink/?LinkID=113216).

## INPUTS

### ChargerUps.PowerShell.Devices.CucDevice

Блок от Connect-CucDevice.

## OUTPUTS

### System.Management.Automation.PSObject

Объект на замер: Time, затем свойство на каждое показание.

## NOTES

## RELATED LINKS
