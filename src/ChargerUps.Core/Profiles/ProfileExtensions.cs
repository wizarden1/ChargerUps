using ChargerUps.Core.Plan;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.Core.Profiles;

public static class ProfileExtensions
{
    public static async Task<ChangePlan> PlanAsync(
        this IDevice device,
        DeviceProfile profile,
        bool force = false,
        IReadOnlyCollection<string>? names = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!profile.Fits(device.Model))
        {
            throw new ChargerUpsException(
                new Phrase(
                    "profile.target-mismatch",
                    ("target", string.Join(", ", profile.Target)),
                    ("model", device.Model)
                )
            );
        }

        var catalog = device.Describe();
        var settings = ProfileValues.Of(catalog, profile.Changes).Settings;
        return await device
            .PlanAsync(
                names is null ? settings : Pick(catalog, settings, profile.Path, names),
                force,
                cancellationToken
            )
            .ConfigureAwait(false);
    }

    /// <summary>Always shows the whole profile: a value outside the map's range or rules is marked in Problem, not refused.
    /// Only what cannot be compared at all (unknown name, not a number, wrong model) stops it.</summary>
    public static async Task<IReadOnlyList<CompareRow>> CompareAsync(
        this IDevice device,
        string path,
        CancellationToken cancellationToken = default
    )
    {
        var plan = await device
            .PlanAsync(DeviceProfile.Read(path), force: true, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return
        [
            .. plan.Rows.Select(r => new CompareRow(
                r.Name,
                r.Label,
                r.Current,
                r.Desired,
                r.Unit,
                r.Changed,
                [
                    .. plan
                        .Problems.Where(p => p.Names.Contains(r.Name, StringComparer.OrdinalIgnoreCase))
                        .Select(p => p.Message),
                ]
            )),
        ];
    }

    /// <summary>What would stop the same apply; empty means it would go.</summary>
    public static async Task<IReadOnlyList<Phrase>> CheckAsync(
        this IDevice device,
        string path,
        IReadOnlyCollection<string>? names = null,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var plan = await device
                .PlanAsync(DeviceProfile.Read(path), force: true, names, cancellationToken)
                .ConfigureAwait(false);
            return [.. plan.Problems.Select(p => p.Message)];
        }
        // A dead line is not a problem of the profile: that one goes up
        catch (ChargerUpsException e) when (e is not DeviceException)
        {
            return e is PlanException pe ? pe.Messages : [e.Phrase];
        }
    }

    /// <summary>
    /// Facts the profile recorded about its source unit (firmware, region…) that the connected unit does not share.
    /// A warning, not a refusal; facts this driver does not know are left out.
    /// </summary>
    public static async Task<IReadOnlyList<FactMismatch>> FindFactMismatchesAsync(
        this IDevice device,
        string path,
        CancellationToken cancellationToken = default
    )
    {
        var catalog = device.Describe();
        var known = DeviceProfile
            .Read(path)
            .Facts.Select(f => (f.Value, Parameter: catalog.Find(f.Key)))
            .Where(f => f.Parameter is not null)
            .Select(f => (f.Value, Parameter: f.Parameter!))
            .ToList();
        if (known.Count == 0)
        {
            return [];
        }
        var names = known.Select(f => f.Parameter.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var current = (await device.ReadAsync(names, cancellationToken).ConfigureAwait(false)).ToDictionary(
            v => v.Name,
            v => v.Value,
            StringComparer.OrdinalIgnoreCase
        );
        return
        [
            .. known
                .Select(f => new FactMismatch(
                    f.Parameter.Name,
                    f.Parameter.Label,
                    f.Value,
                    current.GetValueOrDefault(f.Parameter.Name)
                ))
                .Where(m => !Same(m.Profile, m.Device)),
        ];
    }

    // A file and the device may differ in padding and case of text, not in meaning
    private static bool Same(ParameterValue a, ParameterValue? b) =>
        b is not null && string.Equals(a.ToString().Trim(), b.ToString().Trim(), StringComparison.OrdinalIgnoreCase);

    public static async Task<ProfileApplyResult> ApplyProfileAsync(
        this IDevice device,
        string path,
        ProfileApplyOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        options ??= new ProfileApplyOptions();
        // The rule check inside covers a partial pick: unpicked parameters keep their device values
        var plan = await device
            .PlanAsync(DeviceProfile.Read(path), options.Force, options.Names, cancellationToken)
            .ConfigureAwait(false);
        var foreign = await device.FindFactMismatchesAsync(path, cancellationToken).ConfigureAwait(false);
        var left = ProfileValues.Of(device.Describe(), DeviceProfile.Read(path).Changes).Message;
        var rollback = ProfileBackups.IsBackup(path, options.BackupDir);
        string? backup = null;
        if (!options.NoBackup && !rollback && plan.Changes.Any())
        {
            var reason = $"Backup before {System.IO.Path.GetFileName(path)}";
            backup = await ProfileBackups
                .SaveAsync(device, options.BackupDir, reason, cancellationToken)
                .ConfigureAwait(false);
        }
        var report = await device
            .ApplyAsync(plan, options.Force, options.Progress, cancellationToken)
            .ConfigureAwait(false);
        return new ProfileApplyResult(
            report.Rows,
            [.. foreign.Select(m => m.Message), .. left is null ? Array.Empty<Phrase>() : [left], .. report.Warnings],
            backup,
            rollback
        );
    }

    // Keeps only the named parameters of a profile; the rest stay as they are on the device
    private static List<KeyValuePair<string, ParameterValue>> Pick(
        DeviceCatalog catalog,
        IReadOnlyList<KeyValuePair<string, ParameterValue>> settings,
        string path,
        IReadOnlyCollection<string> names
    )
    {
        var keep = settings
            .Where(c => catalog.Find(c.Key) is { } p && names.Contains(p.Name, StringComparer.OrdinalIgnoreCase))
            .ToList();
        var found = keep.Select(c => catalog.Find(c.Key)!.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = names.Where(n => !found.Contains(n)).ToList();
        if (missing.Count > 0)
        {
            throw new ChargerUpsException(
                new Phrase("profile.not-in", ("path", path), ("names", string.Join(", ", missing)))
            );
        }

        return keep;
    }
}
