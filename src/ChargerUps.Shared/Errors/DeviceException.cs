using ChargerUps.Shared.Text;

namespace ChargerUps.Shared.Errors;

/// <summary>
/// The device or its line failed: a refused request, silence, a port that would not open or went away.
/// A driver turns its transport's errors into this, so nothing above it knows the transport.
/// </summary>
public sealed class DeviceException(Phrase phrase, Exception? innerException = null)
    : ChargerUpsException(phrase, innerException);
