namespace ChargerUps.Shared.Device;

/// <summary>
/// A driver that also reads another program's settings files as profile values. Optional: a driver that knows
/// no such files leaves it out.
/// </summary>
public interface IProfileImport
{
    /// <summary>The kinds of file it reads, for the open dialog.</summary>
    IReadOnlyList<ImportKind> ImportKinds { get; }

    /// <summary>
    /// A file it cannot read stops with a <c>ChargerUpsException</c>; a value the unit cannot take over the line
    /// is left out with a note.
    /// </summary>
    ImportedProfile Import(string path);
}
