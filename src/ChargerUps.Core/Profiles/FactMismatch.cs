using ChargerUps.Shared.Device;
using ChargerUps.Shared.Text;

namespace ChargerUps.Core.Profiles;

/// <summary>A fact the profile recorded about its source unit that the connected unit does not share.</summary>
public sealed record FactMismatch(string Name, string Label, ParameterValue Profile, ParameterValue? Device)
{
    public Phrase Message => new("profile.foreign", ("name", Name), ("profile", Profile), ("device", Device));
}
