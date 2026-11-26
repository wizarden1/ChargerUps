using System.Windows.Data;
using System.Windows.Markup;
using ChargerUps.Shared.Text;

namespace ChargerUps.Gui;

/// <summary>
/// {l:Word prefix}: an item that is a value, not text (a chart span, a filter, a language), shown as the text of
/// prefix.value; a value without one shows as it is.
/// </summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class WordExtension(string prefix) : MarkupExtension
{
    [ConstructorArgument("prefix")]
    public string Prefix { get; } = prefix;

    /// <summary>Where the value sits on the item; the item itself when empty.</summary>
    public string Path { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        // The language rides along only to redo the text when it changes
        var binding = new MultiBinding
        {
            Converter = WordConverter.Instance,
            ConverterParameter = Prefix,
            Mode = BindingMode.OneWay,
        };
        binding.Bindings.Add(new Binding(Path));
        binding.Bindings.Add(new Binding(nameof(Lang.Language)) { Source = Lang.Current });
        return binding.ProvideValue(serviceProvider);
    }
}
