using System.Management.Automation;

namespace ChargerUps.PowerShell.Completion;

/// <summary>Tab offers the connected unit's parameter names from the given set.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class CompleteNamesAttribute(NameSet names) : ArgumentCompleterAttribute, IArgumentCompleterFactory
{
    public NameSet Names { get; } = names;

    public IArgumentCompleter Create() => new NameCompleter(Names);
}
