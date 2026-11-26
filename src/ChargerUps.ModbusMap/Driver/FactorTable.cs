using ChargerUps.ModbusMap.Schema;

namespace ChargerUps.ModbusMap.Driver;

/// <summary>The factor of a register: the one the device reports for its group, else the map's nominal one.</summary>
internal sealed class FactorTable(IReadOnlyDictionary<string, double?> fromDevice)
{
    /// <summary>A map without a scaling register: every factor is the nominal one.</summary>
    public static FactorTable Nominal { get; } = new(new Dictionary<string, double?>());

    /// <summary>Source says where the factor comes from, as the map marks it: manual, inferred, with /nominal when the device gave none.</summary>
    public (double Value, string Source) Of(MapRegister def)
    {
        if (def.Factor is not { } factor)
        {
            return (1, "none");
        }
        if (factor.Group is not null && fromDevice.GetValueOrDefault(factor.Group) is { } reported)
        {
            return (reported, factor.Source ?? "");
        }
        return (factor.Nominal, $"{factor.Source}/nominal");
    }

    /// <summary>False when the device reports the register's group with no factor: it has no such values.</summary>
    public bool Supports(MapRegister def) =>
        def.Factor?.Group is not { } group || !fromDevice.TryGetValue(group, out var reported) || reported is not null;
}
