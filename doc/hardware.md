# Connecting to the unit: the first day with hardware

## DRS over RS485

1. DIP switches 2 and 3 OFF (programmable); otherwise the preset applies.
2. RS485, the unit's RJ45 socket: pin 7 = D+ → A+, pin 6 = D− → B−, pin 8 = GND_AUX → GND. Checked on a DRS-480-48: the wiring text in the MEAN WELL manual says the opposite, the pin table is right. The unit stays silent — swap A and B.
3. Connect: «Connection» — RS485 and the adapter's COM port, «Connect». On the «Device» tab the manufacturer is MEANWELL and the model is yours (DRS-480-48, say): the address and the byte order are right. Something does not match — the map gets fixed, not the code.
4. On the «Settings» tab open a profile: whatever differs from the unit is highlighted, «Apply…» writes it with a backup first.
5. The «Monitoring» tab — readings while charging; «Write CSV» keeps them in `logs\`.

## DRS with CAN through the SBP-001 programmer

The DRS-…CAN models speak CAN instead of Modbus. **No such unit has been connected yet:** the program follows the MEAN WELL manual here and is checked on its simulator only.

1. DIP switches 2 and 3 OFF, as above.
2. The SBP-001 to the computer by USB, its SBP#2 cable to the unit's RJ45 socket: pin 6 = CANH, pin 7 = CANL, pin 8 = GND_AUX.
3. «Map» — drs, «Connection» — CAN, SBP-001 and its COM port, «Connect». The address is 0x00–0x03 by A0/A1 on CN12; 0x03 with no jumpers.
4. «Model … is not in map» means the unit gives its name in a way the manual does not mention. Add that name to `models` in `data\maps\drs.map.json` with a copy of the plain model's entry, DRS-480-48 for a DRS-480-48CAN.

## NPB through the SBP-001 programmer

1. DIP switches 2 and 3 OFF: only the first curve is programmable, the others are presets.
2. The SBP-001 to the computer by USB, its SBP#1 cable to the charger's CN71. Swap the connector with the mains off: CN71 carries +12 V aux. While the cable is in, Remote ON-OFF is open and the charger's output is off: the SBP-001 is for setting up, not for watching it charge.
3. Mains on, a few seconds' wait. «Map» — npb, «Connection» — CAN, SBP-001 and its COM port, «Connect». The status bar shows the programmer (SBP-001 REV 01.3, say). The address is 0x00–0x03 by A0/A1 on CN71; 0x03 with nothing connected.
4. Profiles, backups and the «Device» tab work as with a DRS. New charge settings take effect after the mains, Remote ON-OFF or the output is switched off and on — putting the jumper back into CN71 does it.
5. «Disconnect» returns the programmer to UART: a green LED means it is free. A programmer that does not answer at all needs unplugging from USB.

## Checking the map against your unit

For a model or firmware the map has not met yet. It needs the source and the .NET 10 SDK, and it only reads: nothing is written to the unit. Disconnect the window first (the port is busy otherwise), then from the repository root:

```
dotnet run tools/check-device.cs -- COM5
```

COM5 is your port; the address is found by itself, or give it after the port. The map is drs unless named after the address: `-- COM5 0x03 npb` for an NPB. It prints the passport, the scaling factors the map guessed (raw value, scaled value, the map's default) and whether reading registers in blocks gives the same as one by one. The last line says whether there is anything to look at; if there is, the map needs fixing.

For an NPB there is also a probe that needs no map: every command of the MEAN WELL manual through the SBP-001, the answer raw, decoded and timed, then twenty reads back to back. It writes nothing and returns the programmer to UART at the end:

```
dotnet run tools/probe-sbp.cs -- COM5
```
