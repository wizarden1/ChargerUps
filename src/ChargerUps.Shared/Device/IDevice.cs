using ChargerUps.Shared.Catalog;
using ChargerUps.Shared.Errors;

namespace ChargerUps.Shared.Device;

/// <summary>
/// The driver contract. The core says *what* must end up in the device; *how* (order, packing into commands,
/// timing, checking each step) is the driver's business, and frames, CRC and pauses are the transport's.
/// A failure of the device or its line leaves a driver as <see cref="DeviceException"/>, whatever the transport threw.
/// </summary>
public interface IDevice : IAsyncDisposable
{
    string Model { get; }
    string Family { get; }
    string Driver { get; }

    /// <summary>Where the line goes, in its kind's terms: COM5, a host and port, the model a simulator plays.</summary>
    string Connection { get; }

    /// <summary>Who answers on the bus: the device's address there.</summary>
    string Address { get; }

    /// <summary>What the program sets on the line and the device must match: 115200 8N1, a frame format, a bit rate.</summary>
    string Line { get; }
    string Language { get; }

    DeviceCatalog Describe();

    /// <summary>
    /// The driver itself checks now and then that the device still answers, and opens again a line that failed
    /// (a port gone with its USB adapter). Off until asked for.
    /// </summary>
    bool KeepAlive { get; set; }

    /// <summary>What the last exchange or check showed; every exchange counts, with or without <see cref="KeepAlive"/>.</summary>
    LinkState Link { get; }

    /// <summary>The link went down or came back. Raised on whatever thread noticed it.</summary>
    event EventHandler<LinkState>? LinkChanged;

    /// <summary>All names in one call, so the driver can fetch neighbouring registers together.</summary>
    Task<IReadOnlyList<DeviceValue>> ReadAsync(
        IReadOnlyList<string> names,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Every change at once (canonical name -> normalised value); one result per name. Without force the driver stops
    /// at the first failure, because later steps may depend on it; with force each step stands alone.
    /// </summary>
    Task<IReadOnlyList<ApplyResult>> ApplyAsync(
        IReadOnlyDictionary<string, ParameterValue> changes,
        bool force,
        IProgress<ApplyProgress>? progress = null,
        CancellationToken cancellationToken = default
    );
}
