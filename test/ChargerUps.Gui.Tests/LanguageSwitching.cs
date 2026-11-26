using Xunit;

namespace ChargerUps.Gui.Tests;

/// <summary>The language is the window's, one for all: tests that switch it run alone.</summary>
[CollectionDefinition(nameof(LanguageSwitching), DisableParallelization = true)]
public sealed class LanguageSwitching;
