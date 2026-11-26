using ChargerUps.Shared.Text;
using Xunit;

[assembly: AssemblyFixture(typeof(ChargerUps.Battery.Tests.English))]

namespace ChargerUps.Battery.Tests;

/// <summary>Messages read in English, whatever the machine's language.</summary>
public sealed class English
{
    public English() => Lang.Current.Use("en");
}
