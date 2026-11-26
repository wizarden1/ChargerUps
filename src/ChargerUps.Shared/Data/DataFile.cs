using System.Text.Json;
using ChargerUps.Shared.Errors;
using ChargerUps.Shared.Text;

namespace ChargerUps.Shared.Data;

public static class DataFile
{
    /// <summary>Reads and parses a file the user edits by hand: unreadable or broken is theirs to fix, not a bug.</summary>
    /// <param name="what">The id of the kind of file, as the message names it.</param>
    public static T Load<T>(string path, string what, Func<string, T> parse)
    {
        try
        {
            return parse(File.ReadAllText(path));
        }
        catch (JsonException e)
        {
            // The serializer's own messages name the place; a converter's message does not
            object place =
                e.Path is { Length: > 0 } at && !e.Message.Contains(at, StringComparison.Ordinal)
                    ? new Phrase("file.place", ("at", at), ("line", e.LineNumber + 1))
                    : "";
            throw new ChargerUpsException(Broken(what, path, e.Message, place), e);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ChargerUpsException(Broken(what, path, e.Message, ""), e);
        }
    }

    // The parser's and the system's own words stay as they came: they are the detail, the frame is ours
    private static Phrase Broken(string what, string path, string detail, object place) =>
        new("file.broken", ("what", new Phrase(what)), ("path", path), ("detail", detail), ("place", place));
}
