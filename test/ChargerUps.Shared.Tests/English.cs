using ChargerUps.Shared.Text;
using Xunit;

[assembly: AssemblyFixture(typeof(ChargerUps.Shared.Tests.English))]

namespace ChargerUps.Shared.Tests;

/// <summary>Messages read in English, whatever the machine's language.</summary>
public sealed class English
{
    public English() => Lang.Current.Use("en");
}
