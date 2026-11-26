using System.Reflection;

namespace ChargerUps.Gui.Tests;

/// <summary>A device whose driver does not judge its line; nothing on it is meant to be called.</summary>
public class NoLineDevice : DispatchProxy
{
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
        throw new NotSupportedException(targetMethod?.Name);
}
