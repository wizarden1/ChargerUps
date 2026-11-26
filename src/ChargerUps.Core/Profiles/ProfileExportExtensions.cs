using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using ChargerUps.Core.Plan;
using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.Core.Profiles;

/// <summary>Device parameters to a profile file.</summary>
public static class ProfileExportExtensions
{
    private static readonly JsonSerializerOptions JsonOut = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// Saves parameters as a profile: by default every writable one with its device value (a full backup);
    /// values given here replace device values and are validated like a write.
    /// </summary>
    /// <param name="describeDevice">
    /// Adds the device's own facts (the catalog's info parameters: serial, firmware…) for later reference;
    /// reading a profile ignores them.
    /// </param>
    /// <param name="facts">The source unit's facts of an opened profile, kept as they were; ignored with describeDevice.</param>
    public static async Task<string> ExportAsync(
        this IDevice device,
        string path,
        IReadOnlyCollection<string>? names = null,
        IEnumerable<KeyValuePair<string, ParameterValue>>? values = null,
        IReadOnlyList<string>? target = null,
        string? profileName = null,
        string? description = null,
        bool describeDevice = false,
        IReadOnlyList<KeyValuePair<string, ParameterValue>>? facts = null,
        CancellationToken cancellationToken = default
    )
    {
        var catalog = device.Describe();
        var overrides = Overrides(device.Model, catalog, values ?? []);
        var selected = Select(catalog, names, values is null ? null : overrides);
        var toRead = selected.Where(p => !overrides.ContainsKey(p.Name)).Select(p => p.Name).ToList();
        var current = await CurrentAsync(device, toRead, cancellationToken).ConfigureAwait(false);
        var targets = Targets(device.Model, target);

        var set = new JsonObject();
        foreach (var p in selected)
        {
            set[p.Name] = Node(
                overrides.TryGetValue(p.Name, out var given) ? given : current.GetValueOrDefault(p.Name)
            );
        }
        var doc = new JsonObject
        {
            ["name"] = profileName
                ?? string.Create(CultureInfo.InvariantCulture, $"{device.Model} {DateTime.Now:yyyy-MM-dd HH:mm}"),
        };
        if (!string.IsNullOrWhiteSpace(description))
        {
            doc["description"] = description;
        }
        doc["target"] =
            targets.Count == 1
                ? JsonValue.Create(targets[0])
                : new JsonArray([.. targets.Select(t => (JsonNode?)JsonValue.Create(t))]);
        if (describeDevice)
        {
            doc["device"] = await DeviceFactsAsync(device, catalog, cancellationToken).ConfigureAwait(false);
        }
        else if (facts is { Count: > 0 })
        {
            doc["device"] = new JsonObject(
                facts.Select(f => new KeyValuePair<string, JsonNode?>(f.Key, Node(f.Value)))
            );
        }
        doc["set"] = set;
        await SaveAsync(path, doc, cancellationToken).ConfigureAwait(false);
        return path;
    }

    // The driver says which parameters describe the unit itself; the core does not know their names
    private static async Task<JsonObject> DeviceFactsAsync(
        IDevice device,
        DeviceCatalog catalog,
        CancellationToken cancellationToken
    )
    {
        var info = catalog.Parameters.Where(p => p.Role == ParameterRole.Info).Select(p => p.Name).ToList();
        var facts = new JsonObject();
        foreach (var v in await device.ReadAsync(info, cancellationToken).ConfigureAwait(false))
        {
            facts[v.Name] = Node(v.Value);
        }
        return facts;
    }

    // Every problem with the given values is reported at once
    private static Dictionary<string, ParameterValue> Overrides(
        string model,
        DeviceCatalog catalog,
        IEnumerable<KeyValuePair<string, ParameterValue>> values
    )
    {
        var overrides = new Dictionary<string, ParameterValue>(StringComparer.OrdinalIgnoreCase);
        var errors = new List<Phrase>();
        foreach (var (key, value) in values)
        {
            if (catalog.Find(key) is not { } p)
            {
                errors.Add(new Phrase("plan.unknown", ("name", key)));
                continue;
            }
            var resolved = ChangePlanExtensions.Resolve(model, p, value);
            if (resolved.Error is not null)
            {
                errors.Add(resolved.Error);
            }
            else
            {
                overrides[p.Name] = resolved.Value!;
            }
        }
        if (errors.Count > 0)
        {
            throw new PlanException(errors);
        }
        return overrides;
    }

    // Every setting, or only those named or given a value
    private static List<Parameter> Select(
        DeviceCatalog catalog,
        IReadOnlyCollection<string>? names,
        Dictionary<string, ParameterValue>? overrides
    )
    {
        var writable = catalog.Parameters.Where(KeptInProfile).ToList();
        if (names is null && overrides is null)
        {
            return writable;
        }
        var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in (names ?? []).Concat(overrides?.Keys ?? Enumerable.Empty<string>()))
        {
            var p = catalog.Find(name) ?? throw new PlanException([new Phrase("plan.unknown", ("name", name))]);
            if (!writable.Contains(p))
            {
                throw new PlanException([
                    p.Role == ParameterRole.Command
                        ? new Phrase("profile.command", ("name", p.Name))
                        : new Phrase("profile.not-writable", ("name", p.Name)),
                ]);
            }
            wanted.Add(p.Name);
        }
        // Catalog order, so profiles read top-down like the device's parameter list
        return [.. writable.Where(p => wanted.Contains(p.Name))];
    }

    private static bool KeptInProfile(Parameter p) =>
        p.Role == ParameterRole.Setting
        && p.Writable
        && !p.Protected
        && p.Kind is (ParameterKind.Number or ParameterKind.Enum);

    private static async Task<Dictionary<string, ParameterValue>> CurrentAsync(
        IDevice device,
        List<string> names,
        CancellationToken cancellationToken
    )
    {
        if (names.Count == 0)
        {
            return new Dictionary<string, ParameterValue>(StringComparer.OrdinalIgnoreCase);
        }
        var values = await device.ReadAsync(names, cancellationToken).ConfigureAwait(false);
        return values.ToDictionary(v => v.Name, v => v.Value, StringComparer.OrdinalIgnoreCase);
    }

    private static IReadOnlyList<string> Targets(string model, IReadOnlyList<string>? target)
    {
        var targets = target is { Count: > 0 } ? target : [model];
        if (!targets.Any(t => DeviceProfile.Like(model, t)))
        {
            throw new ChargerUpsException(
                new Phrase("profile.target-misses", ("target", string.Join(", ", targets)), ("model", model))
            );
        }
        return targets;
    }

    private static async Task SaveAsync(string path, JsonObject doc, CancellationToken cancellationToken)
    {
        try
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (dir is not null)
            {
                Directory.CreateDirectory(dir);
            }
            await File.WriteAllTextAsync(path, doc.ToJsonString(JsonOut), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ChargerUpsException(new Phrase("profile.cannot-save", ("path", path), ("detail", e.Message)), e);
        }
    }

    private static JsonValue? Node(ParameterValue? value) =>
        value switch
        {
            ParameterValue.Number n => JsonValue.Create(n.Value),
            ParameterValue.Text t => JsonValue.Create(t.Value),
            _ => null,
        };
}
