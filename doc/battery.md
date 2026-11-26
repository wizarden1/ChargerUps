# Fitting to a battery

«Fit to a battery…» on the «Settings» tab works the charge settings out from the battery itself: its cells, how many in series and in parallel, their capacity. The result goes into «In profile»; nothing is written to the unit until you «Apply…» it.

![The fitting dialog](images/battery.png)

- «Cell / block» — a record of the cell library: a cell for lithium, a 12 V block for lead-acid. A «Base line» record is a chemistry's standard rather than a model; take one when your cell is not in the library. The line below shows the record's limits, capacity and source; red means the data is not checked against the maker's datasheet.
- «in series, S», «in parallel, P», «capacity of one, Ah».

The table, row by row — charge (CV), float, discharge cutoff, charge current, taper current:

- «Library» — the value per cell from the library; «Own» — yours instead, per cell.
- «Battery» — for the whole battery; «To the unit» — what will be written once fitted to the model's range and step. The cutoff has two values: one for UPS mode, one for a forced start from the battery.
- «Status» — how it fitted: ok; rounded to the unit's step; capped or raised to the unit's limit when that side is safe for the battery; does not fit when it is not. A value that does not fit stops the fill.

Below are the notes: what the record does not know, what the program sets for the chemistry (for lithium: the custom curve, no temperature compensation, lithium wake-up on) and what only you can do by hand — DIP switches, protection from charging in the cold.

«Fill «In profile»» puts the values into the profile column. Check them there, save the profile and apply it.

The library and how to add a cell: [Data files](data-files.md#cell-library).
