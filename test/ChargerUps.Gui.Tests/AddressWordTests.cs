using ChargerUps.Gui.ViewModels.Shell;
using ChargerUps.Shared.Text;
using Xunit;

namespace ChargerUps.Gui.Tests;

// The word for "auto" is the window language's: set here, not left to whichever test ran before
[Collection(nameof(LanguageSwitching))]
public sealed class AddressWordTests
{
    [Theory]
    [InlineData("ru")]
    [InlineData("en")]
    public void The_window_language_word_for_auto_means_no_address(string language)
    {
        Lang.Current.Use(language);
        Assert.Null(ConnectionViewModel.ParseSlaveId(Lang.T("address.auto")));
    }
}
