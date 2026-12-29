using Latiprimere.Demo.Presentation;
using Xunit;

namespace Latiprimere.Demo.Tests.Presentation;

public sealed class DisplayNamesTests
{
	[Fact]
	public void GivenAColourModeTheDemoDoesNotKnowWhenNamedThenGivesItsValue()
	{
		// Arrange — ColorMode may grow, and a later value mustn't be hidden
		ColorMode later = (ColorMode)42;

		// Act
		string name = DisplayNames.For(later);

		// Assert
		Assert.Equal("42", name);
	}

	[Fact]
	public void GivenEveryValueOfTheEnumsThatMayGrowWhenNamedThenNoneIsBlank()
	{
		// Arrange
		IEnumerable<string> names =
		[
			.. Enum.GetValues<ColorMode>().Select(DisplayNames.For),
			.. Enum.GetValues<PageOrientation>().Select(DisplayNames.For),
			.. Enum.GetValues<DocumentFormat>().Select(DisplayNames.For),
			.. Enum.GetValues<Finishing>().Select(DisplayNames.For),
			.. Enum.GetValues<IdentifyAction>().Select(DisplayNames.For),
			.. Enum.GetValues<VendorOptionKind>().Select(DisplayNames.For),
		];

		// Act
		List<string> blank = [.. names.Where(string.IsNullOrWhiteSpace)];

		// Assert
		Assert.Empty(blank);
	}

	[Theory]
	[InlineData(true, "Ended, may have printed")]
	[InlineData(false, "Unknown")]
	public void GivenAJobOfUnknownStateWhenNamedThenTellsWhetherItHasEnded(bool isEndUnknown, string expected)
	{
		// Arrange
		PrintJobStatus status = new PrintJobStatus { JobId = "1", State = PrintJobState.Unknown, Timestamp = DateTimeOffset.UnixEpoch, IsEndUnknown = isEndUnknown };

		// Act
		string name = DisplayNames.For(status);

		// Assert
		Assert.Equal(expected, name);
	}

	[Theory]
	[InlineData(true, "Yes")]
	[InlineData(false, "No")]
	[InlineData(null, "Not reported")]
	public void GivenAnAnswerWhenNamedThenSaysYesNoOrNotReported(bool? value, string expected)
	{
		// Arrange — value is yes, no, or not reported

		// Act
		string name = DisplayNames.ForYesNo(value);

		// Assert
		Assert.Equal(expected, name);
	}
}
