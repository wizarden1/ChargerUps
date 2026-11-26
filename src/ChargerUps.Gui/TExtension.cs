using System.Windows.Data;
using System.Windows.Markup;
using ChargerUps.Shared.Text;

namespace ChargerUps.Gui;

/// <summary>{l:T id}: the text for an id, following the language as it changes.</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension(string id) : MarkupExtension
{
    [ConstructorArgument("id")]
    public string Id { get; } = id;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Id}]") { Source = Lang.Current, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
}
