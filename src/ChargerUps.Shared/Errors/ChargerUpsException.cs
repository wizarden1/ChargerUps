using ChargerUps.Shared.Text;

namespace ChargerUps.Shared.Errors;

/// <summary>
/// An error the user can act on: a value out of range, a refused write, a silent line, a broken file.
/// Its phrase is shown in the window's language; any other exception is a bug in the program.
/// </summary>
public class ChargerUpsException(Phrase phrase, Exception? innerException = null) : Exception(phrase.Id, innerException)
{
    public Phrase Phrase { get; } = phrase;

    public override string Message => Phrase.ToString();
}
