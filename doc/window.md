# The window

![The window before connecting](images/connection.png)

The connection bar is at the top, the tabs are in the middle, the log and the status bar are at the bottom. The tabs — «Monitoring», «Settings», «Control», «Device» — work once a unit is connected; profiles open and edit without one.

## Connecting

- «Map» — the kind of unit: `drs` for DRS-240/480, `npb` for the NPB chargers. The map picks the line too: Modbus RTU for a DRS, CAN through the SBP-001 programmer for an NPB.
- «Connection» — «COM port» for a real unit, with the port list next to it; «Refresh» reads the list again after you plug in an adapter. «Simulator» plays a unit of the model you pick: everything works the same and nothing leaves the computer, a safe way to learn the window.
- «Bus address» — «auto» polls every address the map allows and takes the one unit that answers. «Find» only lists who answered: pick one of them when several units share the line. «manual» lets you type the address (0x83 or 131) within the map's range. The tooltip says how the unit's address is set and what each address means.
- «Connect» reads the unit's settings and passport. «Disconnect» lets the port go; for an NPB it also returns the SBP-001 to UART.

«Language» switches the whole window and the parameter names; «auto» follows Windows. «tech names» shows the map's IDs (`CURVE_CV`) instead of names: the IDs profiles are written in.

The map, the connection, the port or simulator model, an address typed by hand, the language and the window size are remembered until the next start.

## The status bar

- «● connected», «⚠ link lost» or «○ not connected». While connected, the program checks every few seconds that the unit answers. When it stops, a message says so and the status turns to «link lost»; it turns back by itself once the unit answers. Tables and profiles stay editable meanwhile.
- The square with a number is the line quality: the percent of the last requests the unit answered at the first try. Click it to test the line — a hundred requests one by one, then a verdict:

  ![The line test](images/line-test.png)

  Occasional losses usually mean interference from a nearby load. Steady losses: check the 120 Ω terminators at both ends of the line, the twisted pair and the common wire (GND).
- Then the connection, the address, the line (115200 8N1 for a DRS, the SBP-001 and its firmware for an NPB), the model and the last message.

The log keeps everything the program did and every error, with the time.

## Command line

`ChargerUps.exe --map npb --lang en` opens with that map and language; `--simulate DRS-480-48` connects to the simulator at start.

The pictures in this folder are taken by the program itself: `ChargerUps.exe --simulate DRS-480-48 --lang en --shots profiles` fills every tab like a user would, saves a picture of each into `profiles\` and exits.
