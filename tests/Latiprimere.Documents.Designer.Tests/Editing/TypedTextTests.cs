using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// A text's styles as it's typed: each character keeps its own, wherever it moves to.
/// </summary>
public sealed class TypedTextTests
{
	private static readonly TextStyle Bold = TextStyle.Default.Bold();

	private static readonly TextStyle Italic = TextStyle.Default.Italic();

	[Fact]
	public void GivenPartsInDifferentStylesWhenReadAndWrittenThenTheyAreTheSame()
	{
		// Arrange
		TextRun[] runs =
		[
			new PlainTextRun { Text = "Total " },
			new PlainTextRun { Text = "due", Style = TypedTextTests.Bold },
			new PlaceholderRun { Placeholder = Placeholder.For("Total", "N2", "0.00"), Style = TypedTextTests.Bold },
			new PageNumberRun { Format = "{0}", Style = TypedTextTests.Italic }
		];

		// Act
		TypedText text = TypedText.Of(runs);

		// Assert
		Assert.Equal("Total due{{Total:N2}}{{$page}}", text.Text);
		Assert.Equal(runs, text.ToRuns(runs));
	}

	[Fact]
	public void GivenALettersInsertedWhenTypedThenWhatFollowsKeepsItsStyle()
	{
		// Arrange
		TextRun[] runs = [new PlainTextRun { Text = "ab" }, new PlainTextRun { Text = "cd", Style = TypedTextTests.Bold }];

		// Act
		TextRun[] typed = TypedText.Of(runs).Replaced(2, 0, "xy", null).ToRuns(runs);

		// Assert
		Assert.Equal([new PlainTextRun { Text = "abxy" }, new PlainTextRun { Text = "cd", Style = TypedTextTests.Bold }], typed);
	}

	[Fact]
	public void GivenAWholeNewStringWhenEditedAsOneThenTheSameStartAndEndKeepTheirStyles()
	{
		// Arrange
		TextRun[] runs = [new PlainTextRun { Text = "Total: " }, new PlainTextRun { Text = "old", Style = TypedTextTests.Bold }, new PlainTextRun { Text = " euros" }];

		// Act
		TextRun[] edited = TextRuns.Parse("Total: newer euros", runs);

		// Assert
		Assert.Equal([new PlainTextRun { Text = "Total: " }, new PlainTextRun { Text = "newer", Style = TypedTextTests.Bold }, new PlainTextRun { Text = " euros" }], edited);
	}

	[Fact]
	public void GivenAPlaceholderPartlyChosenWhenStyledThenAllOfItIs()
	{
		// Arrange
		TextRun[] runs = [new PlainTextRun { Text = "Dear " }, new PlaceholderRun { Placeholder = Placeholder.For("Name") }, new PlainTextRun { Text = "," }];

		// Act
		TextRun[] styled = TypedText.Of(runs).Restyled(3, 5, style => style.Bold(), TextStyle.Default).ToRuns(runs);

		// Assert
		Assert.Equal("Dea", Assert.IsType<PlainTextRun>(styled[0]).Text);
		Assert.Equal(TypedTextTests.Bold, styled[1].Style);
		Assert.Equal(TypedTextTests.Bold, Assert.IsType<PlaceholderRun>(styled[2]).Style);
		Assert.Null(styled[3].Style);
	}

	[Theory]
	[InlineData("Dear {{")]
	[InlineData("Dear {{Nam")]
	[InlineData("Dear {{}}")]
	[InlineData("{{Not a path!}} and {{")]
	public void GivenAPlaceholderHalfTypedWhenWrittenThenItIsTextAndReadsBackTheSame(string typed)
	{
		// Arrange
		TypedText text = TypedText.Of([]).Replaced(0, 0, typed, null);

		// Act
		TextRun[] runs = text.ToRuns([]);

		// Assert
		Assert.Equal(typed, Assert.IsType<PlainTextRun>(Assert.Single(runs)).Text);
	}

	[Fact]
	public void GivenHalfAPlaceholderBeforeAWholeOneWhenWrittenThenTheWholeOneIsStillFilled()
	{
		// Act
		TextRun[] runs = TypedText.Of([]).Replaced(0, 0, "{{Na {{Name}}", null).ToRuns([]);

		// Assert
		Assert.Contains(runs, run => run is PlaceholderRun { Placeholder.Path: "Name" });
	}

	[Fact]
	public void GivenATextEmptiedWhenTypedInAgainThenItGoesOnInTheStyleItHad()
	{
		// Arrange
		TextRun[] runs = [new PlainTextRun { Text = "a", Style = TypedTextTests.Bold }];

		// Act
		TypedText emptied = TypedText.Of(runs).Replaced(0, 1, string.Empty, null);

		// Assert
		Assert.Equal(TypedTextTests.Bold, Assert.Single(emptied.ToRuns(runs)).Style);
		Assert.Equal(TypedTextTests.Bold, emptied.StyleAt(0));
	}

	[Fact]
	public void GivenPlacesInATextWhenAskedForTheirStyleThenItIsThatOfTheCharacterBeforeThemInTheirLine()
	{
		// Arrange
		TypedText text = TypedText.Of([new PlainTextRun { Text = "ab", Style = TypedTextTests.Bold }, new PlainTextRun { Text = "\n" }, new PlainTextRun { Text = "cd", Style = TypedTextTests.Italic }]);

		// Act and assert
		Assert.Equal(TypedTextTests.Bold, text.StyleAt(0));
		Assert.Equal(TypedTextTests.Bold, text.StyleAt(2));
		Assert.Equal(TypedTextTests.Italic, text.StyleAt(3));
		Assert.Equal(TypedTextTests.Italic, text.StyleAt(5));
	}
}
