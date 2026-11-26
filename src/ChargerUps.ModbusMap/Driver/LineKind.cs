namespace ChargerUps.ModbusMap.Driver;

/// <summary>What carries the requests; <see cref="MapDevice.LineKinds"/> says which kinds this driver opens.</summary>
public enum LineKind
{
    Serial,
    Simulated,
}
