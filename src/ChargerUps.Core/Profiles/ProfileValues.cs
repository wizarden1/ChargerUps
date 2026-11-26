using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;
using ChargerUps.Shared.Text;

namespace ChargerUps.Core.Profiles;

/// <summary>
/// A profile's values as this device sees them. A command (output on/off…) is an action, not configuration:
/// a file written before the two were told apart may still hold one, and it is left out, by name.
/// </summary>
public sealed record ProfileValues(
    IReadOnlyList<KeyValuePair<string, ParameterValue>> Settings,
    IReadOnlyList<Parameter> Commands
)
{
    public Phrase? Message =>
        Commands.Count == 0
            ? null
            : new Phrase("profile.commands-left-out", ("names", string.Join(", ", Commands.Select(c => c.Name))));

    public static ProfileValues Of(DeviceCatalog catalog, IEnumerable<KeyValuePair<string, ParameterValue>> values)
    {
        var settings = new List<KeyValuePair<string, ParameterValue>>();
        var commands = new List<Parameter>();
        foreach (var value in values)
        {
            if (catalog.Find(value.Key) is { Role: ParameterRole.Command } command)
            {
                commands.Add(command);
            }
            else
            {
                settings.Add(value);
            }
        }
        return new ProfileValues(settings, commands);
    }
}
