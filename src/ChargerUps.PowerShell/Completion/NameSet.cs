namespace ChargerUps.PowerShell.Completion;

/// <summary>Which of the unit's names a cmdlet takes.</summary>
public enum NameSet
{
    All,
    Settings,
    Commands,

    /// <summary>Live values and whole flag registers, as Get-CucSample takes them.</summary>
    Watched,
}
