#:project ../src/ChargerUps.Can/ChargerUps.Can.csproj
// The tool needs no native publishing; a file-based app turns it on unless told otherwise
#:property PublishAot=false

// Reads a MEAN WELL charger through the SBP-001 programmer on the program's own CAN line, every answer raw, decoded and
// timed, then one read many times back to back: whether the line works on a live unit and whether the charger needs a
// pause between requests. Nothing is written to the charger; at the end the programmer goes back to UART (green LED).
// Close the MEAN WELL program first: it holds the port. Run from the repository root: dotnet run tools/probe-sbp.cs [-- COM5]
using System.Diagnostics;
using System.Globalization;
using System.Text;
using ChargerUps.Can;
using ChargerUps.Shared.Lines;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var portName = args.Length > 0 ? args[0] : "COM5";
try
{
    var opening = Stopwatch.StartNew();
    using var line = CanLine.Open(portName, CanAdapter.Sbp001);
    Console.WriteLine($"{line.Bridge} on {line.Name}, set to CAN in {opening.ElapsedMilliseconds} ms");
    var found = Probe.Scan(line);
    foreach (var address in found)
    {
        Probe.Charger(line, address);
        Probe.BackToBack(line, address);
    }
    return found.Count > 0 ? 0 : 1;
}
// A busy or missing port, or a programmer that does not answer: said in one line, not a stack
catch (CanLineException e)
{
    Console.Error.WriteLine($"{e.Fault} on {e.Port}: {e.Detail}");
    return 1;
}

// The steps of the run, each its own method. The frames are MEAN WELL's: the command low byte first, then the value
internal static class Probe
{
    private const uint ToCharger = 0x000C0100;
    private const uint FromCharger = 0x000C0000;
    private const ushort Model = 0x0082;
    private const ushort CurveCv = 0x00B1;
    private const int BackToBackTimes = 20;

    // What the NPB and DRS answer over CAN, in the order of their command lists
    private static readonly CanCommand[] Commands =
    [
        new(0x0000, "OPERATION", Bits),
        new(0x0020, "VOUT_SET", Volts),
        new(0x0030, "IOUT_SET", Amps),
        new(0x0040, "FAULT_STATUS", Bits),
        new(0x0050, "READ_VIN", Mains),
        new(0x0060, "READ_VOUT", Volts),
        new(0x0061, "READ_IOUT", Amps),
        new(0x0062, "READ_TEMPERATURE_1", Celsius),
        new(0x0070, "READ_FAN_SPEED_1", Rpm),
        new(0x0071, "READ_FAN_SPEED_2", Rpm),
        new(0x0080, "MFR_ID_B0B5", Text),
        new(0x0081, "MFR_ID_B6B11", Text),
        new(0x0082, "MFR_MODEL_B0B5", Text),
        new(0x0083, "MFR_MODEL_B6B11", Text),
        new(0x0084, "MFR_REVISION_B0B5", Hex),
        new(0x0085, "MFR_LOCATION_B0B2", Text),
        new(0x0086, "MFR_DATE_B0B5", Text),
        new(0x0087, "MFR_SERIAL_B0B5", Text),
        new(0x0088, "MFR_SERIAL_B6B11", Text),
        new(0x00B0, "CURVE_CC", Amps),
        new(0x00B1, "CURVE_CV", Volts),
        new(0x00B2, "CURVE_FV", Volts),
        new(0x00B3, "CURVE_TC", Amps),
        new(0x00B4, "CURVE_CONFIG", Bits),
        new(0x00B5, "CURVE_CC_TIMEOUT", Minutes),
        new(0x00B6, "CURVE_CV_TIMEOUT", Minutes),
        new(0x00B7, "CURVE_FV_TIMEOUT", Minutes),
        new(0x00B8, "CHG_STATUS", Bits),
        new(0x00B9, "CHG_RST_VBAT", Volts),
        new(0x00C0, "SCALING_FACTOR", Bits),
        new(0x00C1, "SYSTEM_STATUS", Bits),
        new(0x00C2, "SYSTEM_CONFIG", Bits),
    ];

    // The model's first half from every address a charger can have
    public static List<int> Scan(CanLine line)
    {
        Console.WriteLine();
        Console.WriteLine("Chargers, addresses 0-7:");
        var found = new List<int>();
        for (var address = 0; address < 8; address++)
        {
            var reply = Ask(line, address, Model);
            var model = reply.Answer is { } answer ? Text(Value(answer)) : reply.Missing;
            Console.WriteLine($"  {address}: {model, -20} {reply.Ms, 4} ms");
            if (reply.Answer is not null)
            {
                found.Add(address);
            }
        }
        return found;
    }

    public static void Charger(CanLine line, int address)
    {
        Console.WriteLine();
        Console.WriteLine($"Charger at {address}:");
        var total = Stopwatch.StartNew();
        var missed = 0;
        foreach (var command in Commands)
        {
            var reply = Ask(line, address, command.Code);
            missed += reply.Answer is null ? 1 : 0;
            var value = reply.Answer is { } answer ? command.Decode(Value(answer)) : reply.Missing;
            Console.WriteLine(
                $"  0x{command.Code:X4} {command.Name, -20} {value, -18} {reply.Ms, 4} ms  {reply.Answer}"
            );
        }
        Console.WriteLine(
            $"  {Commands.Length} commands in {total.ElapsedMilliseconds} ms, {missed} without an answer"
        );
    }

    // With no pause between requests a charger that needs one starts to miss
    public static void BackToBack(CanLine line, int address)
    {
        var answered = 0;
        var total = Stopwatch.StartNew();
        for (var i = 0; i < BackToBackTimes; i++)
        {
            answered += Ask(line, address, CurveCv).Answer is null ? 0 : 1;
        }
        Console.WriteLine();
        Console.WriteLine(
            $"Back to back: CURVE_CV {BackToBackTimes} times, {answered} answered, "
                + $"{total.ElapsedMilliseconds / BackToBackTimes} ms each"
        );
    }

    // Asked once, not again, so that a miss shows
    private static Reply Ask(CanLine line, int address, ushort code)
    {
        var watch = Stopwatch.StartNew();
        try
        {
            var answer = line.Request(
                new CanFrame(ToCharger | (uint)address, [(byte)code, (byte)(code >> 8)]),
                f =>
                    f.Id == (FromCharger | (uint)address)
                    && f.Data.Span is [var low, var high, ..]
                    && (low | (high << 8)) == code,
                retries: 0
            );
            return new Reply(answer, "", watch.ElapsedMilliseconds);
        }
        catch (TimeoutException)
        {
            return new Reply(null, "no answer", watch.ElapsedMilliseconds);
        }
        catch (CanLineException e) when (e.Fault == LineFault.Garbled)
        {
            return new Reply(null, "garbled", watch.ElapsedMilliseconds);
        }
    }

    // The answer repeats the command in its first two bytes
    private static byte[] Value(CanFrame answer) => answer.Data.Span[2..].ToArray();

    private static string Text(byte[] data) => $"\"{Encoding.ASCII.GetString(data).TrimEnd('\0', ' ')}\"";

    private static string Volts(byte[] data) => $"{Word(data) * 0.01:0.00} V";

    private static string Mains(byte[] data) => $"{Word(data) * 0.1:0.0} V";

    private static string Amps(byte[] data) => $"{Word(data) * 0.01:0.00} A";

    private static string Celsius(byte[] data) => $"{(short)Word(data) * 0.1:0.0} C";

    private static string Minutes(byte[] data) => $"{Word(data)} min";

    private static string Rpm(byte[] data) => $"{Word(data)} rpm";

    private static string Bits(byte[] data) => $"0x{Word(data):X4}";

    private static string Hex(byte[] data) =>
        string.Join(' ', data.Select(b => b.ToString("X2", CultureInfo.InvariantCulture)));

    // Low byte first; a one-byte value is the byte itself
    private static int Word(byte[] data) =>
        data switch
        {
            [var low, var high, ..] => low | (high << 8),
            [var only] => only,
            _ => 0,
        };
}

internal sealed record CanCommand(ushort Code, string Name, Func<byte[], string> Decode);

internal sealed record Reply(CanFrame? Answer, string Missing, long Ms);
