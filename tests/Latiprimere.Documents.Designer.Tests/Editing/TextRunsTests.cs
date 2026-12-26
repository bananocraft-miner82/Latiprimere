using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// A text element's runs edited as one string, with placeholders in braces as a template's JSON writes them.
/// </summary>
public sealed class TextRunsTests
{
	[Theory]
	[InlineData("{", "}")]
	[InlineData("{{{", "}}")]
	[InlineData("a {", "")]
	public void GivenABraceBeforeAPlaceholderWhenWrittenAndReadThenThePlaceholderIsStillOne(string before, string after)
	{
		// Arrange
		TextRun[] runs = [new PlainTextRun { Text = before }, new PlaceholderRun { Placeholder = Placeholder.For("Name", null, "nobody") }, new PlainTextRun { Text = after + "." }];

		// Act
		string text = TextRuns.Format(runs);

		// Assert: as it was, typed on the pages or in the properties panel
		Assert.Equal(runs, TypedText.Of(runs).ToRuns(runs));
		Assert.Equal(runs, TextRuns.Parse(text, runs));
	}

	[Theory]
	[InlineData("{{", 0)]
	[InlineData("{{{", 1)]
	[InlineData("{{{Na", 1)]
	[InlineData("{{{{", null)]
	[InlineData("{{{Name}}", null)]
	public void GivenBracesBeingTypedWhenLookedForThenALiteralOneBeforeThemIsPassedOver(string text, int? open)
	{
		// Act and assert
		Assert.Equal(open, TextRuns.OpenBraces(text));
	}

	[Fact]
	public void GivenTextWithAPlaceholderWhenReadThenItsRunsKeepTheStyleAndThePlaceholdersDefault()
	{
		// Arrange
		TextStyle style = TextStyle.Default.Bold();
		TextRun[] old = [new PlaceholderRun { Placeholder = Placeholder.For("Name", null, "friend"), Style = style }];

		// Act
		TextRun[] runs = TextRuns.Parse("Dear {{Name}}, order {{Number:D6}} {{{{literal", old);

		// Assert
		Assert.Equal(5, runs.Length);
		Assert.All(runs, run => Assert.Same(style, run.Style));
		Assert.Equal("friend", ((PlaceholderRun)runs[1]).Placeholder.Default);
		Assert.Equal("D6", ((PlaceholderRun)runs[3]).Placeholder.Format);
		Assert.Equal(" {{literal", ((PlainTextRun)runs[4]).Text);
		Assert.Equal("Dear {{Name}}, order {{Number:D6}} {{{{literal", TextRuns.Format(runs));
	}

	[Fact]
	public void GivenAPageNumberWithAFormatOfItsOwnWhenCheckedThenTheTextCantBeEditedAsOneString()
	{
		// Arrange
		TextRun[] styled = [new PlainTextRun { Text = "a" }, new PlainTextRun { Text = "b", Style = TextStyle.Default.Bold() }];
		TextRun[] numbered = [new PlainTextRun { Text = "Page " }, new PageNumberRun { Format = "{0:000}" }];
		TextRun[] plain = [new PlainTextRun { Text = "a" }, new PlaceholderRun { Placeholder = Placeholder.For("B") }];

		// Act and assert
		Assert.True(TextRuns.CanEdit(styled));
		Assert.False(TextRuns.CanEdit(numbered));
		Assert.True(TextRuns.CanEdit(plain));
	}

	[Fact]
	public void GivenPageNumbersInTextWhenReadThenTheyAreRunsOfTheirOwnAndAreWrittenBackTheSame()
	{
		// Arrange
		TextStyle style = TextStyle.Default.Bold();

		// Act
		TextRun[] runs = TextRuns.Parse("{{Number}}: page {{$page}} of {{$pages}}", [new PlainTextRun { Text = "x", Style = style }]);

		// Assert
		Assert.Equal(["{0}", "{1}"], runs.OfType<PageNumberRun>().Select(run => run.Format));
		Assert.All(runs, run => Assert.Same(style, run.Style));
		Assert.Equal("{{Number}}: page {{$page}} of {{$pages}}", TextRuns.Format(runs));
	}

	[Fact]
	public void GivenAPageNumbersWholeFormatWhenWrittenThenItCanBeEdited()
	{
		// Arrange
		TextRun[] runs = [new PageNumberRun { Format = "Page {0} of {1} {{draft}}" }];

		// Act
		string text = TextRuns.Format(runs);

		// Assert
		Assert.True(TextRuns.CanEdit(runs));
		Assert.Equal("Page {{$page}} of {{$pages}} {draft}", text);
	}

	[Fact]
	public void GivenFourBracesBeforeAPageNumbersNameWhenReadThenItIsLiteralText()
	{
		// Act
		TextRun[] runs = TextRuns.Parse("{{{{$page}}", []);

		// Assert
		Assert.Equal("{{$page}}", Assert.IsType<PlainTextRun>(Assert.Single(runs)).Text);
		Assert.Equal("{{{{$page}}", TextRuns.Format(runs));
	}

	[Fact]
	public void GivenWindowsLineEndingsWhenReadThenEachIsOneLineBreak()
	{
		// Act
		TextRun[] runs = TextRuns.Parse("{{Name}}\r\nLeeds", []);

		// Assert
		Assert.Equal("\nLeeds", Assert.IsType<PlainTextRun>(runs[1]).Text);
	}

	[Fact]
	public void GivenAValueThatIsLiteralOrOnePlaceholderWhenReadThenItIsOneOrTheOther()
	{
		// Act
		(string literal, Placeholder? none) = TextRuns.ParseSingle("ABC-123", null);
		(string empty, Placeholder? placeholder) = TextRuns.ParseSingle("{{Number}}", null);

		// Assert
		Assert.Equal("ABC-123", literal);
		Assert.Null(none);
		Assert.Equal(string.Empty, empty);
		Assert.Equal("Number", placeholder!.Path);
		Assert.Throws<ArgumentException>(() => TextRuns.ParseSingle("No. {{Number}}", null));
	}
}
