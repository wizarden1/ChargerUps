# Data files

What the program reads and writes, where it lives and how to edit it by hand. The file formats are a contract between the program and whoever edits the files.

Where things live:

- **What the program reads** — the `data\` folder next to `ChargerUps.exe`: maps, window texts, the cell library. The paths below are relative to the program's folder.
- **What you write** — profiles, backups, monitoring logs — go to `Documents\ChargerUps\`, and the window settings to `%APPDATA%\ChargerUps\settings.json`.
- **A portable copy**, as with Notepad++: put a `settings.json` next to `ChargerUps.exe` (an empty one will do), and the program keeps its settings, profiles, backups and logs beside itself. The drive may be read-only — then it simply saves nothing.

- `data\maps\*.map.json` — the device description: registers, models, rules, identification, scaling factors, monitoring (including which flags mean the charge stages and the mains lost, for the chart), how to read other programs' settings files, data for the emulator.
- `data\maps\*.labels.<language>.json` — names and descriptions in another language.
- `data\lang\<language>.json` — window texts (`en.json`, `ru.json`): `{ "id": "text" }`, values are filled in by name (`{file}`). The program holds ids only; a new language is a new file with the same ids.
- `settings.json` — window settings: language, map, connection kind, port, simulator model, an address typed by hand, window size.
- `profiles\*.json` — what to write to the unit (`target` + `set`), and nothing else. `name` and `description` are for people: the window shows them as the file name's tooltip and keeps them when it saves the profile. Examples are in the repository, `samples\profiles\`.
- Files of MEAN WELL's SBP-001 program (`*.csv`) — «Open…» offers them too when the map of the connected unit reads them (its `imports` block). Such a file opens as a new profile: save it to keep it. What the program sets but the unit takes only from its DIP switches (2 or 3 stages) is left out, with a note in the log.
- `data\library\cells*.json` — the cell library: characteristics from datasheets, with their source.
- `backups\`, `logs\` — appear by themselves: backups before every write and on «Make a backup…» (in the profile format, restored like a profile), and monitoring logs. Commands (output on/off) go into neither a profile nor a backup: they are an action, not a setting. A backup also holds a `device` block — the unit's passport at the time of the backup (manufacturer, model, serial number, firmware versions — what the map marks as device facts). It does not stand in the way of writing: before a write the program compares it with the connected unit and, if the firmware, region or anything else differs, lists that first in the «The profile was taken from another unit» confirmation and logs a warning. The block can be written into a profile by hand too — whatever it holds is compared.

A map is checked when it loads. A word not from the list (`type`, `access`, `fc`, a rule operator, a role in `curve.roles` and `battery.roles`, a chemistry class in `battery.fixed`), a name that points at nothing (in a rule, a role, monitoring), overlapping addresses, a field that does not fit its register — loading stops and lists every problem at once. So a typo made by hand does not change behaviour silently.

The line is described by the map too: the port opens with the baud rate, parity and stop bits from `transport.modbus`. Data bits are always 8; Modbus RTU has no other.

Parameter names: IDs (`CURVE_CV`, `CURVE_CONFIG.TCS`) are permanent keys, profiles and backups are built on them. The human name in English lives in the map (`label`) and is the fallback. Another language is a separate file next to the map, `data\maps\drs.labels.<language>.json`, of the form `{ "ID": "name" }`; a parameter's description goes under the key `desc:ID`. Whatever the file lacks is shown in English.

## Cell library

`data\library\cells.json` — one record per the smallest unit you connect: a cell for lithium, a 12 V block for lead-acid, the whole battery when it comes ready with its own BMS. Units are in the field name, so a current never ends up in Ah:

- `id`, `chemistry` (LTO, LFP, Li-ion, NMC, NCA, LCO, LMO, AGM, GEL, Flooded), `manufacturer`, `model`, `capacityAh`, `nominalV`;
- `maxV` / `minV` — the cell's absolute limits, never to be crossed;
- `chargeV`, `floatV`, `cutoffV` — working voltages per cell when the datasheet gives them; otherwise left empty and entered in the wizard;
- currents `chargeA`|`chargeC`, `maxChargeA`|`maxChargeC`, `taperA`|`taperC` — per cell, in amperes or as a fraction of capacity (one of the two);
- `chargeTempMinC` / `chargeTempMaxC` — charging temperature;
- `tempCompMvPerC` — temperature compensation per record (for a 12 V lead-acid block: −18 = −3 mV/°C per 2 V cell);
- `source` — `verified` (checked against the manufacturer's datasheet or not), `note`, `links`.

Baseline records (`baseline: true`) are a chemistry's standard, not a model: LTO, LiFePO4, Li-ion (NMC/NCA/LCO), AGM 12 V, GEL 12 V. The voltage window is the narrowest of several datasheets, currents are fractions of capacity, capacity is entered in the wizard; what comes from sources and what is an estimate is in `source.note`. A baseline does not fill the gaps of specific models: you pick it explicitly.

The loader reads every `data\library\cells*.json` as one library; a record with an error is skipped with a warning, the rest work. To check after editing by hand: the window logs every skipped record; from the source, `dotnet run tools/check-library.cs` lists them without the window (exit code 1 if there are any).
