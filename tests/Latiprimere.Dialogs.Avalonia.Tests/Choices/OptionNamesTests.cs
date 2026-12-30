using Latiprimere.Dialogs.Avalonia.Choices;
using Latiprimere.Dialogs.Avalonia.Resources;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests.Choices;

public sealed class OptionNamesTests
{
	[Fact]
	public void GivenEveryValueWhenNamedThenNoneShowsItsCodeName()
	{
		// Arrange — two words run together are a name from the code, which a value added later would show
		string[] names =
		[
			.. OptionNamesTests.NameAll<PrintOptionKinds>(kind => kind == PrintOptionKinds.JobName ? "Job name" : OptionNames.GetTitle(kind)),
			.. OptionNamesTests.NameAll<PageOrientation>(OptionNames.GetName), .. OptionNamesTests.NameAll<ColorMode>(OptionNames.GetName),
			.. OptionNamesTests.NameAll<DuplexMode>(OptionNames.GetName), .. OptionNamesTests.NameAll<PrintQuality>(OptionNames.GetName),
			.. OptionNamesTests.NameAll<ScalingMode>(OptionNames.GetName), .. OptionNamesTests.NameAll<Finishing>(OptionNames.GetName),
			.. OptionNamesTests.NameAll<BannerPages>(OptionNames.GetName),
			.. OptionNamesTests.NameAll<ContentOptimization>(OptionNames.GetName),
			.. OptionNamesTests.NameAll<MediaTracking>(OptionNames.GetName)
		];

		// Act
		string[] codeNames =
		[
			.. names.Where(name => name.Zip(name.Skip(1)).Any(pair => char.IsLower(pair.First) && char.IsUpper(pair.Second)))
		];

		// Assert
		Assert.Empty(codeNames);
	}

	[Fact]
	public void GivenAValueAddedLaterWhenNamedThenItIsGivenAsItIs()
	{
		// Arrange
		const DuplexMode later = (DuplexMode)99;

		// Act
		string name = OptionNames.GetName(later);

		// Assert
		Assert.Equal("99", name);
	}

	[Fact]
	public void GivenLimitsWhenDescribedThenOnlyThoseKnownAreNamed()
	{
		// Arrange
		const string title = "Passes";

		// Act
		string[] limits =
		[
			OptionNames.DescribeLimits(title, 1, 10), OptionNames.DescribeLimits(title, 1, null), OptionNames.DescribeLimits(title, null, 10),
			OptionNames.DescribeLimits(title, null, null)
		];

		// Assert
		Assert.Equal
		(
			[
				DialogStrings.FormatProblemWholeNumber(title, 1L, 10L), DialogStrings.FormatProblemWholeNumberMin(title, 1L),
				DialogStrings.FormatProblemWholeNumberMax(title, 10L), DialogStrings.FormatProblemWholeNumberAny(title)
			],
			limits
		);
	}

	/// <summary>Names every value of an enum but its first, the printer's default or none.</summary>
	private static IEnumerable<string> NameAll<T>(Func<T, string> name)
		where T : struct, Enum
	{
		return Enum.GetValues<T>().Where(value => !value.Equals(default(T))).Select(name);
	}
}
