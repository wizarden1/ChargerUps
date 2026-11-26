# Control and Device

## Control

![The «Control» tab](images/control.png)

Commands act on the unit at once: output on/off on a DRS, the output on an NPB. Each row says what the command does, shows its state now — «Read» reads it again — and has a button per value. A button asks first, with what the command does to the unit.

Number commands, such as the output voltage and current of an NPB in power-supply mode, show with their unit; the window cannot run them yet.

Commands are kept in neither profiles nor backups: a profile describes how the unit is set up, a command is something you do to it.

## Device

![The «Device» tab](images/device.png)

The unit's passport: manufacturer, model, serial number, firmware versions, where and when it was made, what its DIP switches set (2 or 3 stages, the curve or a preset) and the scaling factors it reports. Below it, how the unit is connected: map, driver, connection, bus address, line and the language of parameter names. «Read» reads the passport again.

A backup keeps the passport too, so a profile taken from one unit is recognised on another: see [Backups](settings.md#backups).
