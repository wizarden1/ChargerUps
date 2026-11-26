using ChargerUps.ModbusMap.Schema;
using ChargerUps.ModbusRtu;

namespace ChargerUps.ModbusMap.Map;

/// <summary>A name resolved against the map: a register, one field of a bit register, or a composite made of parts.</summary>
public sealed record MapRef(
    string Register,
    string? Field,
    MapRegister? Def,
    MapField? FieldDef,
    IReadOnlyList<MapRef>? Parts
)
{
    public string FullName => Field is null ? Register : $"{Register}.{Field}";
    public MapRegister Reg => Def ?? throw new InvalidOperationException($"{Register} is a composite, not a register");
    public ushort Address => Modbus.Address;
    public RegisterTable Table => Modbus.Table;
    public int Words => Reg.Words;

    private MapAddress Modbus =>
        Reg.Modbus ?? throw new InvalidOperationException($"{Register} has no Modbus address in the map");
}
