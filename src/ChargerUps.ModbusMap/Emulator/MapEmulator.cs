using ChargerUps.Can;
using ChargerUps.ModbusMap.Map;
using ChargerUps.ModbusMap.Schema;
using ChargerUps.ModbusRtu;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Rules;
using ChargerUps.Shared.Text;

namespace ChargerUps.ModbusMap.Emulator;

/// <summary>
/// The device side of a map: answers Modbus requests, and CAN frames when the map speaks CAN, from one register image
/// built from the map's defaults and simulation block. Assumed device behaviour: out-of-range and rule-breaking writes
/// are refused with code 3 over Modbus and ignored over CAN, where a write gets no answer.
/// </summary>
public sealed class MapEmulator
{
    private const int RequestLength = 8;
    private const byte Broadcast = 0;
    private const byte ReadHolding = 3;
    private const byte ReadInput = 4;
    private const byte WriteSingle = 6;
    private const byte ExceptionFlag = 0x80;
    private const byte IllegalFunction = 1;
    private const byte IllegalAddress = 2;
    private const byte IllegalValue = 3;

    // Registers with no Modbus address sit in the image past all Modbus addresses
    private const int FirstFreeSlot = 0x10000;

    private readonly DeviceMap _map;
    private readonly MapModel _model;
    private readonly Dictionary<int, RegisterTable> _tables = [];
    private readonly Dictionary<int, (string Name, MapRegister Def)> _defs = [];
    private readonly Dictionary<int, string> _byCode = [];
    private readonly Dictionary<string, int> _slots = new(StringComparer.OrdinalIgnoreCase);

    public MapEmulator(DeviceMap map, string model, int slaveId)
    {
        _map = map;
        Model = model;
        SlaveId = slaveId;
        _model = map.Data.Models.GetValueOrDefault(model)
            ?? throw new ChargerUpsException(new Phrase("simulator.unknown-model", ("model", model)));
        var start = new StartingWords(map.Data, _model, model);
        var free = FirstFreeSlot;
        foreach (var (name, def) in map.Data.Registers)
        {
            var slot = def.Modbus?.Address ?? free;
            free += def.Modbus is null ? def.Words : 0;
            Place(name, def, slot, start.For(name, def));
            if (def.Can is { } can)
            {
                _byCode[can.Code] = name;
            }
        }
    }

    public string Model { get; }
    public int SlaveId { get; }

    /// <summary>The words the device holds, by Modbus address; a register with none sits past 0xFFFF.</summary>
    public Dictionary<int, ushort> Image { get; } = [];

    /// <summary>Requests addressed here, so tests can count what went over the line.</summary>
    public int Requests { get; private set; }

    /// <summary>A pulled cable: nothing is answered.</summary>
    public bool Silent { get; set; }

    /// <summary>A pulled USB adapter: the port itself fails.</summary>
    public bool Unplugged { get; set; }

    /// <summary>Interference: every Nth request addressed here goes unanswered; 0 for a clean line.</summary>
    public int DropEvery { get; set; }

    public List<(int Address, ushort Value)> Writes { get; } = [];

    public byte[]? Respond(byte[] request)
    {
        if (Unplugged)
        {
            throw new IOException("The device is not connected.");
        }
        if (Silent || request.Length != RequestLength || !ModbusCrc.IsValid(request))
        {
            return null;
        }
        var slave = request[0];
        if (slave != SlaveId && slave != Broadcast)
        {
            return null;
        }
        Requests++;
        if (DropEvery > 0 && Requests % DropEvery == 0)
        {
            return null;
        }
        var function = request[1];
        var address = (request[2] << 8) | request[3];
        var data = (ushort)((request[4] << 8) | request[5]);
        return function switch
        {
            ReadHolding => Read(slave, function, RegisterTable.Holding, address, data),
            ReadInput => Read(slave, function, RegisterTable.Input, address, data),
            WriteSingle => Write(request, address, data),
            _ => Fail(slave, function, IllegalFunction),
        };
    }

    /// <summary>
    /// The same device on a CAN line, as the map's transport.can and can codes say: a frame with the code alone is a
    /// read; with a value after it, a write, which gets no answer.
    /// </summary>
    public CanFrame? Answer(CanFrame frame)
    {
        if (Unplugged)
        {
            throw new IOException("The device is not connected.");
        }
        var can = _map.Data.Transport.Can;
        if (
            Silent
            || can is null
            || frame.Id != CanCodec.Id(can.MessageId.FromMaster, SlaveId)
            || frame.Data.Length < 2
        )
        {
            return null;
        }
        Requests++;
        if (DropEvery > 0 && Requests % DropEvery == 0)
        {
            return null;
        }
        var little = CanCodec.IsLittleEndian(can);
        if (!_byCode.TryGetValue(CanCodec.Code(frame.Data.Span, little), out var name))
        {
            return null;
        }
        var def = _map.Data.Registers[name];
        return frame.Data.Length == 2
            ? CanRead(name, def, can, little)
            : CanWrite(name, def, frame.Data.Span[2..], little);
    }

    /// <summary>A register's value at its nominal factor, as the device would check it.</summary>
    public double ValueOf(string name)
    {
        var def = _map.Data.Registers[name];
        return Image[_slots[name]] * def.NominalFactor;
    }

    /// <summary>A flag of a bit register raised or cleared, as the device would on an event (the mains lost, say).</summary>
    public void Flag(string name, bool raised)
    {
        var flag = _map.Resolve(name);
        var mask = flag.FieldDef?.Mask ?? throw new ArgumentException($"{name} is not a flag", nameof(name));
        var slot = _slots[flag.Register];
        var word = Image.GetValueOrDefault(slot);
        Image[slot] = (ushort)(raised ? word | mask : word & ~mask);
    }

    private void Place(string name, MapRegister def, int slot, ushort[] words)
    {
        _slots[name] = slot;
        for (var i = 0; i < def.Words; i++)
        {
            Image[slot + i] = words[i];
        }
        if (def.Modbus is not { } modbus)
        {
            return;
        }
        _defs[modbus.Address] = (name, def);
        for (var i = 0; i < modbus.Words; i++)
        {
            _tables[modbus.Address + i] = modbus.Table;
        }
    }

    private byte[] Read(byte slave, byte function, RegisterTable table, int address, int count)
    {
        var reply = new List<byte> { slave, function, (byte)(count * 2) };
        for (var a = address; a < address + count; a++)
        {
            if (!_tables.TryGetValue(a, out var found) || found != table)
            {
                return Fail(slave, function, IllegalAddress);
            }
            reply.Add((byte)(Image[a] >> 8));
            reply.Add((byte)(Image[a] & 0xFF));
        }
        return ModbusCrc.Append([.. reply]);
    }

    // A single write is echoed back, except to a broadcast
    private byte[]? Write(byte[] request, int address, ushort data)
    {
        var (slave, function) = (request[0], request[1]);
        if (!_defs.TryGetValue(address, out var reg) || !reg.Def.IsWritable || reg.Def.Words != 1)
        {
            return Fail(slave, function, IllegalAddress);
        }
        if (reg.Def.IsNumber && !Accepts(reg.Name, reg.Def, data * reg.Def.NominalFactor))
        {
            return Fail(slave, function, IllegalValue);
        }
        Image[address] = data;
        Writes.Add((address, data));
        return slave == Broadcast ? null : request;
    }

    private CanFrame CanRead(string name, MapRegister def, MapCanLine can, bool little)
    {
        var command = def.Can!;
        var words = Enumerable.Range(_slots[name], def.Words).Select(a => Image[a]).ToArray();
        byte[] data =
        [
            .. CanCodec.CodeBytes(command.Code, little),
            .. CanCodec.ToBytes(def, words, command.Bytes, little),
        ];
        return new CanFrame(CanCodec.Id(can.MessageId.FromDevice, SlaveId), data);
    }

    private CanFrame? CanWrite(string name, MapRegister def, ReadOnlySpan<byte> value, bool little)
    {
        if (!def.IsWritable || def.Words != 1 || value.Length != def.Can!.Bytes)
        {
            return null;
        }
        var word = CanCodec.ToWords(def, value, little)[0];
        if (def.IsNumber && !Accepts(name, def, word * def.NominalFactor))
        {
            return null;
        }
        Image[_slots[name]] = word;
        Writes.Add((_slots[name], word));
        return null;
    }

    // The device refuses a value outside the model's range, or one that breaks a rule with the other values
    private bool Accepts(string name, MapRegister def, double value)
    {
        var range = _model.Ranges?.GetValueOrDefault(name) ?? def.Range;
        if (range is not null && (value < range[0] || value > range[1]))
        {
            return false;
        }
        var rules = _map.Data.Rules.Select(r => new Rule(r.Left, r.Op, r.Right)).ToList();
        var state = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var other in rules.SelectMany(r => new[] { r.Left, r.Right }))
        {
            state[other] = ValueOf(other);
        }
        if (state.ContainsKey(name))
        {
            state[name] = value;
        }
        return !RuleSet.Check(rules, state).Any();
    }

    private static byte[] Fail(byte slave, byte function, byte code) =>
        ModbusCrc.Append([slave, (byte)(function | ExceptionFlag), code]);
}
