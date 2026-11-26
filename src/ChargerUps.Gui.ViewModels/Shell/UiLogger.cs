using ChargerUps.Shared.Text;
using Microsoft.Extensions.Logging;

namespace ChargerUps.Gui.ViewModels.Shell;

/// <summary>
/// Driver warnings and worse, as lines of the window log. A message the language file knows by its event name
/// (log.&lt;name&gt;) is said in the window's language with the logged values; any other keeps the driver's template.
/// </summary>
internal sealed class UiLogger(MainViewModel shell) : ILogger
{
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter
    )
    {
        if (!IsEnabled(logLevel))
        {
            return;
        }
        var id = $"log.{eventId.Name}";
        shell.Log(
            Lang.Current.Has(id) && state is IReadOnlyList<KeyValuePair<string, object?>> values
                ? new Phrase(id, [.. values.Where(v => v.Key != "{OriginalFormat}")]).ToString()
                : formatter(state, exception)
        );
    }
}
