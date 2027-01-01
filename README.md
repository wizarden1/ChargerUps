# <img src="src/ChargerUps.Gui/Assets/icon.svg" width="40" alt=""> Charger & UPS Configurator

Windows tool to configure and monitor MEAN WELL chargers: DRS-240/480 UPS chargers over RS485 (Modbus RTU), and NPB-450/750/1200/1700 chargers over CAN through MEAN WELL's SBP-001 programmer. DRS models built with CAN go through the SBP-001 too, so far tried on the simulator only. Charge curve, setting profiles with backup and rollback, commands, monitoring with a chart and a line test; on a DRS also the mains thresholds and the UPS mode. Settings files of MEAN WELL's SBP-001 program open as profiles.

Checked on live DRS-240-12, DRS-480-48 and NPB-1700-48 units.

![The «Settings» tab: the unit and a profile side by side, with the charge curve](doc/images/settings.png)

Everything the program knows about a device lives in a map (`data/maps/*.map.json`), not in the code: registers, scaling, rules, models. Another device of the same kind is another map.

## Download

Ready-made builds are on the [Releases](https://github.com/wizarden1/ChargerUps/releases) page:

- `v…` — the program, for Windows x64 with the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0). Unpack anywhere and run `ChargerUps.exe`. It is not signed, so Windows may ask before the first start
- `module-v…` — the PowerShell module, for PowerShell 7.6 or later. Run `Unblock-File` on the zip before unpacking, pwsh does not load files marked as downloaded; then unpack it into a folder from `$env:PSModulePath` and `Import-Module ChargerUps`

## Requirements

- Windows with .NET 10 Desktop Runtime (to run)
- .NET 10 SDK (to build)
- A DRS: a USB–RS485 adapter; a DRS-…CAN: the SBP-001 programmer with its SBP#2 cable. An NPB: the SBP-001 with its SBP#1 cable. Connecting either is in [doc/hardware.md](doc/hardware.md)

## Build

```bash
tools\publish.cmd
```

Output: `bin\` with `ChargerUps.exe` and `data\` beside it. The folder is the whole program; copy it anywhere.

Tests: `dotnet test --solution src\ChargerUps.slnx`

## Usage

- [doc/hardware.md](doc/hardware.md) — connecting the unit, the first day with hardware
- [doc/window.md](doc/window.md) — the window: connecting, the status bar, the line test
- [doc/settings.md](doc/settings.md) — settings and profiles: the table, writing, backups and rollback
- [doc/battery.md](doc/battery.md) — fitting the charge settings to a battery
- [doc/monitoring.md](doc/monitoring.md) — monitoring, the chart, CSV logs
- [doc/control-and-device.md](doc/control-and-device.md) — commands and the unit's passport
- [doc/module.md](doc/module.md) — the PowerShell module: the same work from scripts
- [doc/data-files.md](doc/data-files.md) — maps, profiles, cell library, settings: where they live and how to edit them

The window speaks English and Russian (`data/lang/`).

## Project Structure

```
data/       maps, UI texts, cell library: what the program reads
doc/        how to use it; images/ holds the window's pictures
samples/    example profiles
src/        the program (C#, .NET 10, WPF); developer notes in src/README.md
test/       tests
tools/      publish.cmd, publish-module.cmd, version.ps1; checks of the cell library and of a map against a unit; a read-only probe through the SBP-001
```

## License

MIT, see [LICENSE](LICENSE). The program writes to a charger: check what you apply.
