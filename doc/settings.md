# Settings and profiles

![The «Settings» tab](images/settings.png)

One table shows the unit and a profile side by side: «Device» is what the unit holds now, «In profile» is what the open profile wants written. A profile is a file and works like a document: «Open…», «Save», «Save as…», «Close». With none open, the column belongs to a new profile. «Open…» also takes the settings files of MEAN WELL's SBP-001 program for an NPB; such a file opens as a new profile.

## The table

- «Write» — what «Apply…» will write. Entering a value in «In profile» ticks it.
- «Section», «Parameter», «Description» — where the setting belongs, its name and what it does, from the map.
- «Device» — read from the unit on connecting and by «Read».
- «In profile» — the profile's value: a number, a list of values or an on/off tick. «+» adds the parameter with the unit's value, ready to edit; a right click removes it from the profile.
- «Unit», «Allowed» — the model's range or list of values. What breaks them or the map's rules shows in «Problem».
- «Status» — how the last write went: not written, waiting, writing, reading back, written, error.

«Section» and «Show» filter the rows: one section; everything, only what is in the profile, or only what differs from the unit.

«Profile fits» says which models the profile is for: only the connected one, any of a list, or what the file itself says. A profile for another model does not open against the connected unit.

## The curve

On the right is the charge curve with its stages — CC (current), CV (voltage), float (standby) — and their timeouts. Solid is what the unit holds, dashed is what the profile would make of it; time is not to scale. Widen the window to give the curve room.

## Writing

«Apply…» writes the ticked values of a saved profile; an unsaved one is offered for saving first. Before writing, the program checks the values against the model's ranges and the map's rules (float not above the charge voltage, say) and lists what it is about to write; a refused value says why. With «backup before writing» ticked, the unit's current settings go to `backups\` first. After writing, every value is read back: «written» means the unit holds it.

«without checks» writes even what the program thinks is wrong — for when you are sure the map is mistaken. Everything you step over is listed in the confirmation, the unit itself may still refuse a value (then «error»), and the tick resets after every write.

A profile taken from another unit (other firmware, say) is written all the same; the confirmation lists what differs first.

## Backups

«Make a backup…» saves every writable setting of the unit, with its passport (serial number, firmware), to `backups\` or wherever you choose. «Roll back from a backup…» writes one back, and makes no backup of itself: what it replaces is that backup plus the profile applied after it. A backup is a profile too and opens and edits like one.

Commands such as output on/off go into neither profiles nor backups: they are actions, not settings — see [Control](control-and-device.md#control).

For a DRS on a battery, «Fit to a battery…» fills «In profile» from the cell library: [Fitting to a battery](battery.md).
