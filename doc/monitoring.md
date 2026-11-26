# Monitoring

![The «Monitoring» tab](images/monitoring.png)

Tick on the left what to read — measurements and status flags — and press «Start». Every «interval, s» seconds the program reads them all at once; the newest sample is at the top of the table. Status flags read as words: the raised faults, the charge state, the mode (charging or UPS).

- «Write CSV» also appends every sample to a file in `logs\`, named after the model and the start time.
- «ride out link loss» keeps going through a lost link: sampling waits for the unit and carries on by itself, into the same CSV. Without it, monitoring stops when the link is lost.
- «chart» — how much of the run the chart shows: the last minutes or «all»; «follow» keeps the newest samples in view.

## The chart

Lines are grouped by unit into panes, each with its own axes: volts and amperes above, degrees and mains volts below. The shading shows the charge stage the unit reports; a red line marks where the mains were lost, a green one where they came back.

A click on a line in the legend hides it, another brings it back. The mouse wheel zooms and dragging pans; after that the chart stops following new samples — double-click it to follow again.
