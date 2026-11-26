namespace ChargerUps.Shared.Text;

/// <summary>
/// Words for a person as an id and named values; the language file makes text of them when they are shown, so
/// the code that has something to say needs no language. A value may be a phrase itself.
/// </summary>
public sealed record Phrase(string Id, IReadOnlyList<KeyValuePair<string, object?>> Values)
{
    public Phrase(string id, params (string Name, object? Value)[] values)
        : this(id, [.. values.Select(v => new KeyValuePair<string, object?>(v.Name, v.Value))]) { }

    public override string ToString() => Lang.Current.Say(this);
}
