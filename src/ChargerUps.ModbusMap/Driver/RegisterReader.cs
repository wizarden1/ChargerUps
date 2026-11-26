using ChargerUps.ModbusMap.Map;
using ChargerUps.ModbusRtu;
using ChargerUps.Shared.Text;
using Microsoft.Extensions.Logging;

namespace ChargerUps.ModbusMap.Driver;

/// <summary>
/// Reads registers by name: neighbours in one request instead of one request each. A run the device refuses is read
/// register by register, and the limit drops to that for the session.
/// </summary>
internal sealed partial class RegisterReader(ModbusLine line, byte slaveId, ReadLimit limit, ILogger log)
{
    /// <summary>Words of every register, by name. A timeout is not caught: silence means nobody is there.</summary>
    public async Task<Dictionary<string, ushort[]>> ReadAsync(
        IEnumerable<MapRef> refs,
        int retries,
        CancellationToken cancellationToken
    )
    {
        var words = new Dictionary<string, ushort[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var run in Runs(refs, limit.MaxWords))
        {
            var (block, refusal) = await TryReadRunAsync(run, retries, cancellationToken).ConfigureAwait(false);
            if (block is not null)
            {
                Slice(run, block, words);
                continue;
            }
            foreach (var r in run)
            {
                words[r.Register] = await ReadOneAsync(r, retries, cancellationToken).ConfigureAwait(false);
            }
            // Only now is it clear the device answers, just not to blocks
            limit.MaxWords = 1;
            LogBlockRefused(log, run.Count, $"0x{run[0].Address:X4}", refusal);
        }
        return words;
    }

    /// <summary>Registers that sit next to each other in one table, grouped into runs of at most maxWords.</summary>
    internal static List<List<MapRef>> Runs(IEnumerable<MapRef> refs, int maxWords)
    {
        var unique = refs.DistinctBy(r => (r.Table, r.Register)).OrderBy(r => r.Table).ThenBy(r => r.Address);
        var runs = new List<List<MapRef>>();
        var size = 0;
        foreach (var r in unique)
        {
            var last = runs.Count > 0 ? runs[^1][^1] : null;
            var joins = last is not null && last.Table == r.Table && last.Address + last.Words == r.Address;
            if (joins && size + r.Words <= maxWords)
            {
                runs[^1].Add(r);
                size += r.Words;
                continue;
            }
            runs.Add([r]);
            size = r.Words;
        }
        return runs;
    }

    // A refusal of a single register is the caller's to hear; only a refused block is worth a second try
    private async Task<(ushort[]? Block, Phrase? Refusal)> TryReadRunAsync(
        List<MapRef> run,
        int retries,
        CancellationToken cancellationToken
    )
    {
        var count = (ushort)run.Sum(r => r.Words);
        try
        {
            return (
                await line.ReadRegistersAsync(slaveId, run[0].Address, count, run[0].Table, retries, cancellationToken)
                    .ConfigureAwait(false),
                null
            );
        }
        catch (ModbusDeviceException e) when (run.Count > 1)
        {
            return (null, LineWords.Of(e));
        }
    }

    private Task<ushort[]> ReadOneAsync(MapRef r, int retries, CancellationToken cancellationToken) =>
        line.ReadRegistersAsync(slaveId, r.Address, (ushort)r.Words, r.Table, retries, cancellationToken);

    private static void Slice(List<MapRef> run, ushort[] block, Dictionary<string, ushort[]> words)
    {
        var at = 0;
        foreach (var r in run)
        {
            words[r.Register] = block[at..(at + r.Words)];
            at += r.Words;
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Device refused a read of {Count} registers from {Address} ({Reason}); reading one register at a time from now on"
    )]
    private static partial void LogBlockRefused(ILogger logger, int count, string address, Phrase? reason);
}
