using System.Globalization;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// What each kind of property takes (ADR 0081, VD-8 step 2): what's allowed as it's typed, and how a number steps.
/// </summary>
public sealed class PropertyInputTests : IDisposable
{
	/// <summary>The culture to put back.</summary>
	private readonly CultureInfo culture = CultureInfo.CurrentCulture;

	/// <summary>
	/// Initialises a new instance of the <see cref="PropertyInputTests"/> class, with numbers written with a point.
	/// </summary>
	public PropertyInputTests()
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		CultureInfo.CurrentCulture = this.culture;
	}

	[Theory]
	[InlineData("0", true)]
	[InlineData("12.5", true)]
	[InlineData("1 cm", true)]
	[InlineData("-1", false)]
	[InlineData("wide", false)]
	[InlineData("", false)]
	public void GivenALengthWhenCheckedThenOnlyOneOfZeroOrMoreIsAllowed(string text, bool allowed)
	{
		Assert.Equal(allowed, NumberInput.Length().Check(text) is null);
	}

	[Theory]
	[InlineData("nl-NL", "0,5")]
	[InlineData("en-GB", "0.5")]
	public void GivenACultureWhenAPointOrACommaIsTypedThenBothAreTheDecimalAndTheCulturesIsShown(string name, string shown)
	{
		// Arrange
		CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);

		// Act and assert
		foreach (string typed in new[] { "0.5", "0,5", " 0.5 mm", "0,05 cm" })
		{
			Assert.Null(NumberInput.Length().Check(typed));
			Assert.Equal(shown, PropertyValues.FormatLength(PropertyValues.ParseLength(typed)));
		}

		Assert.Equal((1.5, 1.5), (PropertyValues.ParseNumber("1.5"), PropertyValues.ParseNumber("1,5")));
		Assert.Equal(new Edges(Length.FromMillimeters(0.5), Length.FromMillimeters(1.5), Length.Zero, Length.FromMillimeters(2)), PropertyValues.ParseEdges("0.5 1,5 0 2"));
		Assert.Equal(shown, NumberInput.Length().Stepped(name == "nl-NL" ? "0.4" : "0,4", up: true, fine: true));
		Assert.NotNull(NumberInput.Length().Check("1,000.5"));
		Assert.NotNull(NumberInput.Length().Check("1.2.3"));
		Assert.NotNull(NumberInput.Whole(0).Check("2,5"));
	}

	[Fact]
	public void GivenLimitsWhenANumberIsOutsideThemThenTheReasonSaysThem()
	{
		// Arrange
		NumberInput level = NumberInput.Whole(0, 8, isOptional: true);

		// Act and assert
		Assert.Null(level.Check(string.Empty));
		Assert.Null(level.Check("8"));
		Assert.Contains("0 to 8", level.Check("9"), StringComparison.Ordinal);
		Assert.NotNull(level.Check("2.5"));
		Assert.Contains("at least 1", NumberInput.Whole(1).Check("0"), StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("10", true, false, "10.5")]
	[InlineData("10", false, true, "9.9")]
	[InlineData("0.2", false, false, "0")]
	[InlineData("0", false, false, null)]
	[InlineData("1 cm", true, false, "10.5")]
	[InlineData("wide", true, false, null)]
	public void GivenALengthWhenSteppedThenItGoesByAHalfOrATenthAndStopsAtItsLeast(string text, bool up, bool fine, string? expected)
	{
		Assert.Equal(expected, NumberInput.Length().Stepped(text, up, fine));
	}

	[Fact]
	public void GivenNoNumberWhenSteppedThenItStartsFromTheSizeOnThePage()
	{
		// Arrange
		NumberInput width = NumberInput.Length(isOptional: true, () => 40);

		// Act and assert
		Assert.Equal("40.5", width.Stepped(string.Empty, up: true, fine: false));
		Assert.Equal("39.5", width.Stepped(string.Empty, up: false, fine: false));
		Assert.Equal("1", NumberInput.Whole(1, isOptional: true).Stepped(string.Empty, up: true, fine: false));
		Assert.Null(NumberInput.Whole(1, isOptional: true).Stepped(string.Empty, up: false, fine: false));
	}

	[Fact]
	public void GivenALeastThatIsntAllowedWhenSteppedDownThenItStopsAboveIt()
	{
		// Arrange: a font's size, more than 0
		NumberInput size = new NumberInput { Least = 0, IsLeastExcluded = true, Most = 1000 };

		// Act and assert
		Assert.Null(size.Stepped("1", up: false, fine: false));
		Assert.Null(size.Stepped("1000", up: true, fine: false));
		Assert.NotNull(size.Check("0"));
	}

	[Fact]
	public void GivenColoursAndEdgesWhenCheckedThenOnlyWhatCanBeReadIsAllowed()
	{
		Assert.Null(new ColorInput().Check("#1F4E79"));
		Assert.NotNull(new ColorInput().Check("blue-ish"));
		Assert.NotNull(new ColorInput().Check(string.Empty));
		Assert.Null(new ColorInput { IsOptional = true }.Check(string.Empty));
		Assert.Null(new EdgesInput().Check("1 2 3 4"));
		Assert.NotNull(new EdgesInput().Check("1 2 3 -4"));
	}

	[Fact]
	public void GivenAPathWhenCheckedThenOnlyOneThatCanBeReadIsAllowed()
	{
		// Arrange
		OutlineTarget target = OutlineTarget.Element(ElementPath.Root(DesignPart.Content));
		PathInput repeat = new PathInput(TemplatePathUse.Repeat, target, isPlaceholder: false);
		PathInput data = new PathInput(TemplatePathUse.Text, target, isPlaceholder: true);

		// Act and assert
		Assert.Null(repeat.Check("Customer.Lines"));
		Assert.Null(repeat.Check(string.Empty));
		Assert.Equal(DesignerStrings.FormatPathInvalid("a b"), repeat.Check("a b"));
		Assert.Equal("{{Number}}", data.Write("Number"));
		Assert.Equal("Number", data.Read("{{Number}}"));
	}
}
