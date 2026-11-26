namespace ChargerUps.ModbusMap.Driver;

/// <summary>Where a line goes, in its kind's own terms: a COM port, or the model a simulator plays.</summary>
public sealed record LineAddress(LineKind Kind, string Target)
{
    public static LineAddress Serial(string port) => new(LineKind.Serial, port);

    public static LineAddress Simulated(string model) => new(LineKind.Simulated, model);
}
