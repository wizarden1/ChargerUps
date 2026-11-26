using System.Globalization;

namespace ChargerUps.Can;

internal static class Hex
{
    public static string Of(IEnumerable<byte> bytes) =>
        string.Join(' ', bytes.Select(b => b.ToString("X2", CultureInfo.InvariantCulture)));
}
