using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// A text element's runs edited as one string, with placeholders in braces as a template's JSON writes them.
/// </summary>
public sealed class TextRunsTests
{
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
	public void GivenRunsStyledDifferentlyOrWithAPageNumberWhenCheckedThenTheyCantBeEditedAsOneString()
	{
		// Arrange
		TextRun[] styled = [new PlainTextRun { Text = "a" }, new PlainTextRun { Text = "b", Style = TextStyle.Default.Bold() }];
		TextRun[] numbered = [new PlainTextRun { Text = "Page " }, new PageNumberRun()];
		TextRun[] plain = [new PlainTextRun { Text = "a" }, new PlaceholderRun { Placeholder = Placeholder.For("B") }];

		// Act and assert
		Assert.False(TextRuns.CanEdit(styled));
		Assert.False(TextRuns.CanEdit(numbered));
		Assert.True(TextRuns.CanEdit(plain));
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
