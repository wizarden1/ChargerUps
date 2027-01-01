---
document type: cmdlet
external help file: ChargerUps.PowerShell.dll-Help.xml
HelpUri: ''
Locale: ru
Module Name: ChargerUps
PlatyPS schema version: 2024-05-01
title: Connect-CucDevice
---

# Connect-CucDevice

## SYNOPSIS

Подключает блок через COM-порт или симулятор.

## SYNTAX

### Port (Default)

```
Connect-CucDevice [-Map] <string> [-Port] <string> [-Address <int>] [-Bus <MapBus>]
 [<CommonParameters>]
```

### Simulator

```
Connect-CucDevice [-Map] <string> -Simulate <string> [-Address <int>] [-Bus <MapBus>]
 [<CommonParameters>]
```

## DESCRIPTION

Карта перечисляет шины, которые бывают у её блоков: для drs это RS485 с Modbus RTU и CAN, для npb — только CAN. Берётся первая, если -Bus не указывает другую. RS485 работает через любой адаптер USB-RS485, CAN — через программатор SBP-001. Без -Address опрашиваются адреса из карты, и берётся единственный ответивший блок.

Остальные команды работают с этим блоком, пока не подключён другой. Закончив, отключи его, в скрипте — в блоке finally: до этого порт занят, а SBP-001 остаётся в режиме CAN.

Пока кабель SBP-001 вставлен в NPB, выход зарядника выключен.

## EXAMPLES

### Пример 1: DRS на порту COM3

```powershell
Connect-CucDevice drs COM3
```

Адрес находится опросом.

### Пример 2: Без оборудования

```powershell
Connect-CucDevice drs -Simulate DRS-480-48
```

Здесь безопасно проверить скрипт до настоящего блока.

### Пример 3: DRS в исполнении с CAN

```powershell
Connect-CucDevice drs COM5 -Bus Can
```

COM5 — порт SBP-001.

### Пример 4: В скрипте

```powershell
try {
    Connect-CucDevice npb COM5 | Out-Null
    Get-CucValue CURVE_*
}
finally {
    Disconnect-CucDevice
}
```

Порт освободится, даже если чтение не удалось.

## PARAMETERS

### -Address

Адрес блока на шине, 0x83 или 131. Нужен, если отвечает больше одного блока.

```yaml
Type: System.Int32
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

### -Bus

Шина, на которой блок: Modbus или Can. Нужен, если блок не на первой шине своей карты, например DRS в исполнении с CAN. Шины каждой карты показывает Get-CucMap.

```yaml
Type: ChargerUps.ModbusMap.Schema.MapBus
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
AcceptedValues:
- Modbus
- Can
HelpMessage: ''
```

### -Map

Имя карты, drs или npb, либо путь к файлу *.map.json. Список показывает Get-CucMap.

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

### -Port

COM-порт адаптера USB-RS485 или SBP-001.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Port
  Position: 1
  IsRequired: true
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Simulate

Модель, которую изобразить вместо подключения к порту. Значения читаются и пишутся, как у настоящего блока.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Simulator
  Position: Named
  IsRequired: true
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

## OUTPUTS

### ChargerUps.PowerShell.Devices.CucDevice

Блок: Model, Map, Connection, Address, Line и Connected. Сохрани его в переменную, если работаешь с несколькими блоками сразу.

## NOTES

## RELATED LINKS
