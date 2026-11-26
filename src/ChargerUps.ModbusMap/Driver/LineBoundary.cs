using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Lines;
using ChargerUps.Shared.Text;

namespace ChargerUps.ModbusMap.Driver;

/// <summary>The contract's side of the line: whatever the transport threw leaves the driver as a DeviceException.</summary>
internal static class LineBoundary
{
    /// <param name="where">Address and port, for the message when nobody answers.</param>
    public static async Task<T> RunAsync<T>(Phrase where, Func<Task<T>> work)
    {
        try
        {
            return await work().ConfigureAwait(false);
        }
        catch (TimeoutException e)
        {
            throw new DeviceException(new Phrase("line.no-answer", ("where", where)), e);
        }
        catch (LineException e)
        {
            throw new DeviceException(LineWords.Of(e), e);
        }
    }

    public static async Task RunAsync(Phrase where, Func<Task> work) =>
        await RunAsync(where, async () =>
            {
                await work().ConfigureAwait(false);
                return true;
            })
            .ConfigureAwait(false);
}
