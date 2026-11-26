using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Device;

namespace ChargerUps.Gui.ViewModels.Shell;

/// <summary>
/// One connected device for the window. Operations take turns: a monitor sample never cuts into a write.
/// The window drops a session at once on disconnect; closing waits for whatever is running.
/// </summary>
public sealed class DeviceSession(IDevice device, Action<string?>? setLanguage = null) : IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _closed;

    public IDevice Device { get; } = device;
    public DeviceCatalog Catalog => Device.Describe();

    public async Task<T> RunAsync<T>(
        Func<IDevice, CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken = default
    )
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            ObjectDisposedException.ThrowIf(_closed, this);
            return await operation(Device, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Names only: the driver rebuilds its catalog without touching the bus.</summary>
    public Task SetLanguageAsync(string? language) =>
        RunAsync(
            (_, _) =>
            {
                if (setLanguage is null)
                {
                    throw new NotSupportedException($"Driver {Device.Driver} has no label languages");
                }

                setLanguage(language);
                return Task.FromResult(true);
            }
        );

    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            await Device.DisposeAsync();
        }
        finally
        {
            _gate.Release();
        }
    }
}
