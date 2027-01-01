using ChargerUps.Can;
using ChargerUps.ModbusMap.Schema;

namespace ChargerUps.ModbusMap.Driver;

/// <summary>Where a line goes, in its kind's own terms: a COM port, or the model a simulator plays.</summary>
/// <param name="Bus">The bus the unit is on; the map's first when not said.</param>
/// <param name="Adapter">What is on the port when the bus is CAN. RS485 adapters are not told apart: each is just a port.</param>
public sealed record LineAddress(
    LineKind Kind,
    string Target,
    MapBus? Bus = null,
    CanAdapter Adapter = CanAdapter.Sbp001
)
{
    public static LineAddress Serial(string port, MapBus? bus = null, CanAdapter adapter = CanAdapter.Sbp001) =>
        new(LineKind.Serial, port, bus, adapter);

    public static LineAddress Simulated(string model, MapBus? bus = null) => new(LineKind.Simulated, model, bus);
}
