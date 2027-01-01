---
document type: cmdlet
external help file: ChargerUps.PowerShell.dll-Help.xml
HelpUri: ''
Locale: en-US
Module Name: ChargerUps
PlatyPS schema version: 2024-05-01
title: Connect-CucDevice
---

# Connect-CucDevice

## SYNOPSIS

Connects to a unit on a COM port, or to a simulated one.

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

The map lists the buses its units can have: RS485 with Modbus RTU and CAN for drs, CAN alone for npb. The first one is taken unless -Bus says otherwise. RS485 goes through any USB-RS485 adapter, CAN through the SBP-001 programmer. Without -Address the addresses of the map are polled, and the one unit that answers is taken.

The unit becomes the default for the other cmdlets until another one is connected. Disconnect it when done, in the finally block of a script: until then the port stays busy and the SBP-001 stays on CAN.

While the SBP-001 cable is in an NPB, the output of the charger is off.

## EXAMPLES

### Example 1: A DRS on COM3

```powershell
Connect-CucDevice drs COM3
```

The address is found by polling.

### Example 2: Without hardware

```powershell
Connect-CucDevice drs -Simulate DRS-480-48
```

A safe place to try a script before it meets a real unit.

### Example 3: A DRS built with CAN

```powershell
Connect-CucDevice drs COM5 -Bus Can
```

COM5 is the port of the SBP-001.

### Example 4: In a script

```powershell
try {
    Connect-CucDevice npb COM5 | Out-Null
    Get-CucValue CURVE_*
}
finally {
    Disconnect-CucDevice
}
```

The port is freed even when reading fails.

## PARAMETERS

### -Address

The address of the unit on the bus, 0x83 or 131. Needed when more than one unit answers.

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

The bus the unit is on, Modbus or Can. Needed for a unit that is not on the first bus of its map, such as a DRS built with CAN. Get-CucMap shows the buses of each map.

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

The name of a map, drs or npb, or a path to a *.map.json file. Get-CucMap lists them.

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

The COM port of the USB-RS485 adapter or of the SBP-001.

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

A model to simulate instead of opening a port. Its values are read and written as on a real unit.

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

This cmdlet supports the common parameters: -Debug, -ErrorAction, -ErrorVariable,
-InformationAction, -InformationVariable, -OutBuffer, -OutVariable, -PipelineVariable,
-ProgressAction, -Verbose, -WarningAction, and -WarningVariable. For more information, see
[about_CommonParameters](https://go.microsoft.com/fwlink/?LinkID=113216).

## INPUTS

## OUTPUTS

### ChargerUps.PowerShell.Devices.CucDevice

The unit: Model, Map, Connection, Address, Line and Connected. Keep it to work with several units at once.

## NOTES

## RELATED LINKS
