using ChargerUps.Shared.Device;
using Xunit;

namespace ChargerUps.Shared.Tests;

public class ParameterValueTests
{
    [Fact]
    public void Numbers_and_text_convert_in_freely_and_out_only_as_what_they_are()
    {
        ParameterValue number = 54;
        ParameterValue text = "off";
        Assert.Equal(new ParameterValue.Number(54.0), number);
        Assert.Equal(("54", "off"), (number.ToString(), text.ToString()));
        Assert.Equal((54.0, "off"), ((double)number, (string)text));
        Assert.Throws<InvalidCastException>(() => (double)text);
        Assert.Throws<InvalidCastException>(() => (string)number);
    }
}
