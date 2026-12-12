using System.Globalization;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// Values as the properties panel shows them and reads them back: lengths in millimetres or with a unit, edges as
/// one, two or four lengths, colours, widths of row items and columns, and text that may be left out.
/// </summary>
public sealed class PropertyValuesTests : IDisposable
{
	private readonly CultureInfo culture = CultureInfo.CurrentCulture;

	public PropertyValuesTests()
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
	}

	public void Dispose()
	{
		CultureInfo.CurrentCulture = this.culture;
	}

	[Theory]
	[InlineData("12.5", 12.5)]
	[InlineData(" 10 mm ", 10)]
	[InlineData("1cm", 10)]
	[InlineData("1 in", 25.4)]
	[InlineData("72 pt", 25.4)]
	public void GivenALengthWhenReadThenItIsInMillimetresUnlessAUnitFollows(string text, double millimetres)
	{
		// Act
		Length length = PropertyValues.ParseLength(text);

		// Assert
		Assert.Equal(millimetres, length.Millimeters, 6);
	}

	[Theory]
	[InlineData("")]
	[InlineData("wide")]
	[InlineData("10 km")]
	[InlineData("NaN")]
	public void GivenTextThatIsNoLengthWhenReadThenItIsRefusedSayingWhat(string text)
	{
		// Act
		FormatException exception = Assert.Throws<FormatException>(() => PropertyValues.ParseLength(text));

		// Assert
		Assert.Contains("isn't a length", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenOneTwoOrFourLengthsWhenReadAsEdgesThenEachSideIsSet()
	{
		// Act
		Edges all = PropertyValues.ParseEdges("5");
		Edges symmetric = PropertyValues.ParseEdges("5 10");
		Edges each = PropertyValues.ParseEdges("1 2 3 4");

		// Assert
		Assert.Equal(Edges.All(Length.FromMillimeters(5)), all);
		Assert.Equal(Edges.Symmetric(Length.FromMillimeters(5), Length.FromMillimeters(10)), symmetric);
		Assert.Equal(Length.FromMillimeters(3), each.Right);
		Assert.Equal("5", PropertyValues.FormatEdges(all));
		Assert.Equal("1 2 3 4", PropertyValues.FormatEdges(each));
		Assert.Throws<FormatException>(() => PropertyValues.ParseEdges("1 2 3"));
	}

	[Fact]
	public void GivenWidthsOfEachKindWhenReadAndWrittenThenTheyComeBackTheSame()
	{
		// Act
		ItemWidth[] widths = PropertyValues.ParseItemWidths("3*; *; auto; 25");

		// Assert
		Assert.Equal([ItemWidth.Relative(3), ItemWidth.Relative(1), ItemWidth.Auto(), ItemWidth.Fixed(Length.FromMillimeters(25))], widths);
		Assert.Equal("3*; 1*; auto; 25", PropertyValues.FormatItemWidths(widths));
	}

	[Fact]
	public void GivenValuesThatMayBeLeftOutWhenEmptyThenTheyAreNone()
	{
		// Act and assert
		Assert.Null(PropertyValues.ParseOptionalLength(" "));
		Assert.Null(PropertyValues.ParseOptionalColor(string.Empty));
		Assert.Null(PropertyValues.ParseOptionalInteger(string.Empty));
		Assert.Null(PropertyValues.ParseOptionalText("  "));
		Assert.Equal(Color.FromHex("#1F4E79"), PropertyValues.ParseOptionalColor("1f4e79"));
		Assert.Equal("#1F4E79", PropertyValues.FormatColor(Color.FromHex("#1F4E79")));
	}
}
