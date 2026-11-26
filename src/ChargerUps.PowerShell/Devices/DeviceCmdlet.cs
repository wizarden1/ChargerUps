using System.Management.Automation;
using ChargerUps.Core.Plan;
using ChargerUps.PowerShell.Values;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.PowerShell.Devices;

/// <summary>A cmdlet that works with a connected unit: the one given with -Device, else the last one connected.</summary>
public abstract class DeviceCmdlet : CucCmdlet
{
    /// <summary>A unit from Connect-CucDevice; the last one connected without it.</summary>
    [Parameter(ValueFromPipeline = true)]
    public CucDevice? Device { get; set; }

    protected CucDevice? Chosen => Device ?? DeviceRegistry.Current;

    protected CucDevice Target => Chosen ?? throw new ChargerUpsException(new Phrase("ps.not-connected"));

    /// <summary>
    /// Names as the device knows them: a pattern takes every candidate it matches, an exact name may be an alias.
    /// A name the unit does not have is an error of its own; the rest are read all the same.
    /// </summary>
    protected List<string> Resolve(IEnumerable<string> names, IReadOnlyList<string> candidates, DeviceCatalog catalog)
    {
        var picked = new List<string>();
        foreach (var name in names)
        {
            if (WildcardPattern.ContainsWildcardCharacters(name))
            {
                var pattern = new WildcardPattern(name, WildcardOptions.IgnoreCase);
                picked.AddRange(candidates.Where(pattern.IsMatch));
                continue;
            }
            var known = candidates.FirstOrDefault(c => string.Equals(c, name, StringComparison.OrdinalIgnoreCase))
                ?? catalog.Find(name)?.Name;
            if (known is null)
            {
                var phrase = new Phrase("ps.no-parameter", ("model", catalog.Model), ("name", name));
                WriteError(Error(new ChargerUpsException(phrase)));
                continue;
            }
            picked.Add(known);
        }
        return [.. picked.Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>-WhatIf lists the changes, -Confirm asks with them; the caption says what kind of write it is.</summary>
    protected bool ShouldWrite(CucDevice unit, IEnumerable<PlanRow> changes, string caption)
    {
        var lines = string.Join(
            Environment.NewLine,
            changes.Select(c =>
                Lang.T("ps.change", ("name", c.Name), ("from", c.Current?.ToString() ?? "—"), ("to", c.Desired))
            )
        );
        return ShouldProcess(
            Lang.T("ps.what-if", ("device", unit), ("changes", lines)),
            Lang.T("ps.confirm", ("device", unit), ("changes", lines)),
            Lang.T(caption)
        );
    }

    /// <summary>A row per parameter; a failed one is an error too, so $? and -ErrorAction see it.</summary>
    protected void Report(IEnumerable<WriteRow> rows, IEnumerable<Phrase> warnings)
    {
        foreach (var warning in warnings)
        {
            WriteWarning(warning.ToString());
        }
        foreach (var r in rows)
        {
            var before = r.Current is null ? null : Plain(r.Current);
            WriteObject(new CucWrite(r.Name, before, Plain(r.Desired), r.Status, r.Message?.ToString()));
            if (r.Status == WriteStatus.Error)
            {
                var phrase = r.Message ?? new Phrase("ps.write-failed", ("name", r.Name));
                WriteError(Error(new ChargerUpsException(phrase)));
            }
        }
    }
}
