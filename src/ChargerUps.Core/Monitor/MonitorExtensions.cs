using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.Core.Monitor;

public static class MonitorExtensions
{
    /// <summary>Telemetry only; flags of one register are one item. Default marks the driver's suggested selection.</summary>
    public static IEnumerable<MonitorItem> MonitorItems(this DeviceCatalog catalog)
    {
        var groups = catalog.Groups.ToDictionary(g => g.Name, StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in catalog.Parameters.Where(p => p.Role == ParameterRole.Telemetry))
        {
            if (p.Kind == ParameterKind.Flag)
            {
                if (!seen.Add(p.Group))
                {
                    continue;
                }

                groups.TryGetValue(p.Group, out var g);
                yield return new MonitorItem(
                    p.Group,
                    g?.Label ?? p.Group,
                    g is null ? p.Section : g.Section,
                    MonitorKind.Flags,
                    catalog.Monitor.Contains(p.Group)
                );
                continue;
            }
            yield return new MonitorItem(
                p.Name,
                p.Label,
                p.Section,
                MonitorKind.Value,
                catalog.Monitor.Contains(p.Name)
            );
        }
    }

    /// <summary>One read per sample, so the driver can fetch neighbouring registers together. An alias is shown under its real name.</summary>
    public static async Task<MonitorSample> SampleAsync(
        this IDevice device,
        IReadOnlyList<string>? names = null,
        CancellationToken cancellationToken = default
    )
    {
        var catalog = device.Describe();
        var watched = (names is { Count: > 0 } ? names : catalog.Monitor)
            .Select(n => catalog.Find(n)?.Name ?? n)
            .ToList();
        if (watched.Count == 0)
        {
            throw new ChargerUpsException(new Phrase("monitor.no-names"));
        }

        var all = await device.ReadAsync(watched, cancellationToken).ConfigureAwait(false);
        var values = new List<KeyValuePair<string, ParameterValue>>();
        foreach (var n in watched)
        {
            // A field watched beside its whole register comes back twice: once on its own, once among the flags
            if (all.FirstOrDefault(v => string.Equals(v.Name, n, StringComparison.OrdinalIgnoreCase)) is { } own)
            {
                values.Add(new(n, own.Value));
                continue;
            }
            var raised = all.Where(v =>
                    v.Name.StartsWith(n + ".", StringComparison.OrdinalIgnoreCase)
                    && catalog.Find(v.Name)?.Kind == ParameterKind.Flag
                    && v.Value is ParameterValue.Number { Value: 1 }
                )
                .Select(v => v.Name.Split('.')[^1])
                .Distinct(StringComparer.OrdinalIgnoreCase);
            values.Add(new(n, string.Join(',', raised)));
        }
        return new MonitorSample(DateTime.Now, values);
    }

    public static Task<IReadOnlyList<DeviceValue>> SnapshotAsync(
        this IDevice device,
        CancellationToken cancellationToken = default
    ) => device.ReadAsync([.. device.Describe().Parameters.Select(p => p.Name)], cancellationToken);
}
