namespace ChargerUps.Shared.Data;

public static class DataSpelling
{
    /// <summary>An enum member as the data files spell it: boostVoltage, leadAcid, u16.</summary>
    public static string Of<T>(T value)
        where T : struct, Enum => System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
}
