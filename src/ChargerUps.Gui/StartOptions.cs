namespace ChargerUps.Gui;

/// <summary>
/// Command line: --map name; --lang ru|en|auto; --simulate MODEL connects to the simulator at start;
/// --shots DIR then fills every tab, saves a picture of each, writes a pick into the simulator, saves the log and exits (code 1 if anything failed).
/// </summary>
internal sealed record StartOptions(string? Map, string? Language, string? Simulate, string? Shots)
{
    public static StartOptions Parse(IReadOnlyList<string> args)
    {
        string? Value(string name)
        {
            var i = args.ToList().FindIndex(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
            return i >= 0 && i + 1 < args.Count ? args[i + 1] : null;
        }
        return new StartOptions(Value("--map"), Value("--lang"), Value("--simulate"), Value("--shots"));
    }
}
