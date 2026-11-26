using System.Globalization;
using System.Text;
using ChargerUps.Core.Monitor;
using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.Gui.ViewModels.Monitor;

/// <summary>The sample log: one CSV file per set of columns, values as the device gives them, flags as ids.</summary>
internal static class MonitorCsv
{
    // Two files in one second, as a quick change of the set makes, get a counter instead of sharing a name
    public static string NewFile(string dir, string model)
    {
        Directory.CreateDirectory(dir);
        var stem = Path.Combine(dir, $"{model}-{DateTime.Now:yyyyMMdd-HHmmss}");
        var path = $"{stem}.csv";
        for (var n = 2; File.Exists(path); n++)
        {
            path = $"{stem}-{n}.csv";
        }
        return path;
    }

    public static string TimeOf(MonitorSample sample) => sample.Time.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    public static void Append(string path, MonitorSample sample, bool header)
    {
        var lines = new List<string>();
        if (header)
        {
            lines.Add(Line([MonitorViewModel.TimeColumn, .. sample.Values.Select(v => v.Key)]));
        }
        lines.Add(Line([TimeOf(sample), .. sample.Values.Select(v => UiText.Show(v.Value))]));
        try
        {
            File.AppendAllLines(path, lines, new UTF8Encoding(false));
        }
        // Excel holding the file open is the usual cause
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ChargerUpsException(new Phrase("error.csv-append", ("path", path), ("message", e.Message)), e);
        }
    }

    private static string Line(IEnumerable<string> cells) =>
        string.Join(',', cells.Select(c => $"\"{c.Replace("\"", "\"\"")}\""));
}
