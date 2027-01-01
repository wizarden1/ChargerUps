namespace ChargerUps.ModbusMap.Driver;

/// <summary>A real unit behind a COM port, or a simulated one. The bus is another matter: see <see cref="LineAddress"/>.</summary>
public enum LineKind
{
    Serial,
    Simulated,
}
