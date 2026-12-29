using Xunit;

namespace Latiprimere.Common.Tests.Choices;

public sealed class PageRangeTextTests
{
	[Theory]
	[InlineData(null, "")]
	[InlineData("", "")]
	[InlineData("  ", "")]
	[InlineData("3", "3")]
	[InlineData("1-3, 7", "1-3, 7")]
	[InlineData(" 1 - 3 ;7,", "1-3, 7")]
	[InlineData("1–3", "1-3")]
	[InlineData("2, 5-", "2, 5-")]
	public void GivenPagesWhenReadThenTheyAreWrittenTheSame(string? text, string expected)
	{
		// Arrange — what was typed, and how it is written back

		// Act
		(IReadOnlyList<PageRange> ranges, PageRangeFault fault, _) = PageRangeText.Read(text);

		// Assert
		Assert.Equal(PageRangeFault.None, fault);
		Assert.Equal(expected, PageRangeText.Write(ranges));
	}

	[Theory]
	[InlineData("a", "a")]
	[InlineData("0", "0")]
	[InlineData("3-1", "3-1")]
	[InlineData("-3", "-3")]
	[InlineData("1-2-3", "1-2-3")]
	[InlineData("1, 2.5", "2.5")]
	[InlineData("99999999999", "99999999999")]
	public void GivenTextThatIsNotPagesWhenReadThenTheProblemNamesIt(string text, string part)
	{
		// Arrange — what was typed, and the part that isn't pages

		// Act
		(IReadOnlyList<PageRange> ranges, PageRangeFault fault, string wrong) = PageRangeText.Read(text);

		// Assert
		Assert.Empty(ranges);
		Assert.Equal((PageRangeFault.Invalid, part), (fault, wrong));
	}

	[Theory]
	[InlineData("7, 1-3", "1-3")]
	[InlineData("1-3, 3", "3")]
	[InlineData("5-, 9", "9")]
	public void GivenPagesOutOfOrderWhenReadThenTheProblemNamesThem(string text, string part)
	{
		// Arrange — what was typed, and the part out of order

		// Act
		(IReadOnlyList<PageRange> ranges, PageRangeFault fault, string wrong) = PageRangeText.Read(text);

		// Assert
		Assert.Empty(ranges);
		Assert.Equal((PageRangeFault.OutOfOrder, part), (fault, wrong));
	}
}
