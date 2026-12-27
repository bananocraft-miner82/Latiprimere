using Xunit;

namespace Latiprimere.Documents.Tests;

/// <summary>
/// Page settings: the paper's size as read, margins kept at least as wide as the printer's, landscape, and borderless
/// pages only where the printer can print them.
/// </summary>
public sealed class PageSettingsTests
{
	[Fact]
	public void GivenAPaperSizeWhenSettingsAreMadeThenThePageIsPortraitWithTenMillimetreMargins()
	{
		// Arrange
		PageSettings settings = PageSettings.For(MediaSize.A4);

		// Act and Assert
		Assert.False(settings.IsLandscape);
		Assert.Equal(210, settings.Width.Millimeters, 6);
		Assert.Equal(297, settings.Height.Millimeters, 6);
		Assert.Equal(Edges.All(Length.FromMillimeters(10)), settings.Margins);
		Assert.Equal(190, settings.ContentWidth.Millimeters, 6);
		Assert.Equal(Edges.Zero, settings.MinimumMargins);
	}

	[Fact]
	public void GivenAPrinterThatCantPrintNearTheEdgeWhenSettingsAreMadeThenMarginsAreWidenedToItsOwn()
	{
		// Arrange — 12.7 mm at the bottom, 4 mm elsewhere
		PrinterCapabilities capabilities = PageSettingsTests.Printer(4, 4, 4, 12.7, canPrintBorderless: false);

		// Act
		PageSettings settings = PageSettings.ForPrinter(capabilities, MediaSize.A4);

		// Assert
		Assert.Equal(10, settings.Margins.Left.Millimeters, 6);
		Assert.Equal(12.7, settings.Margins.Bottom.Millimeters, 6);
		Assert.Equal(4, settings.MinimumMargins.Left.Millimeters, 6);
	}

	[Fact]
	public void GivenAPrinterThatListsNoMarginsWhenSettingsAreMadeThenFiveMillimetresAreTheLeast()
	{
		// Arrange
		PrinterCapabilities capabilities = new PrinterCapabilities();

		// Act
		PageSettings settings = PageSettings.ForPrinter(capabilities, MediaSize.A4);

		// Assert
		Assert.Equal(Edges.All(Length.FromMillimeters(5)), settings.MinimumMargins);
	}

	[Fact]
	public void GivenAMarginNarrowerThanThePrintersWhenSetThenThrowsArgumentOutOfRangeNamingTheSide()
	{
		// Arrange
		PageSettings settings = PageSettings.ForPrinter(PageSettingsTests.Printer(4, 4, 4, 12.7, canPrintBorderless: false), MediaSize.A4);

		// Act
		Action set = () => settings.WithMargins(Length.FromMillimeters(6));

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(set);
		Assert.Contains("bottom margin", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenMarginsThatLeaveNoRoomWhenSetThenThrowsArgumentOutOfRange()
	{
		// Arrange
		PageSettings settings = PageSettings.For(MediaSize.A6);

		// Act
		Action set = () => settings.WithMargins(Length.FromMillimeters(60));

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(set);
	}

	[Fact]
	public void GivenLandscapeWhenSetThenThePageIsTurnedAndEachMarginIsAtLeastThePrintersWidest()
	{
		// Arrange
		PageSettings settings = PageSettings.ForPrinter(PageSettingsTests.Printer(4, 4, 4, 12.7, canPrintBorderless: false), MediaSize.A4).WithMargins(new Edges(Length.FromMillimeters(5), Length.FromMillimeters(5), Length.FromMillimeters(5), Length.FromMillimeters(15)));

		// Act
		PageSettings landscape = settings.Landscape();

		// Assert
		Assert.True(landscape.IsLandscape);
		Assert.Equal(297, landscape.Width.Millimeters, 6);
		Assert.Equal(210, landscape.Height.Millimeters, 6);
		Assert.Equal(12.7, landscape.Margins.Left.Millimeters, 6);
		Assert.Equal(15, landscape.Margins.Bottom.Millimeters, 6);
		Assert.False(landscape.Portrait().IsLandscape);
	}

	[Fact]
	public void GivenAPrinterThatPrintsToTheEdgeWhenBorderlessThenThereAreNoMargins()
	{
		// Arrange
		PageSettings settings = PageSettings.ForPrinter(PageSettingsTests.Printer(4, 4, 4, 4, canPrintBorderless: true), MediaSize.A4);

		// Act
		PageSettings borderless = settings.Borderless();

		// Assert
		Assert.True(borderless.IsBorderless);
		Assert.Equal(Edges.Zero, borderless.Margins);
		Assert.Equal(Edges.Zero, borderless.MinimumMargins);
		Assert.Equal(Length.FromMillimeters(1), borderless.WithMargins(Length.FromMillimeters(1)).Margins.Left);
	}

	[Fact]
	public void GivenAPrinterThatCantPrintToTheEdgeWhenBorderlessThenThrowsInvalidOperation()
	{
		// Arrange
		PageSettings settings = PageSettings.ForPrinter(PageSettingsTests.Printer(4, 4, 4, 4, canPrintBorderless: false), MediaSize.A4);

		// Act
		Action borderless = () => settings.Borderless();

		// Assert
		InvalidOperationException exception = Assert.Throws<InvalidOperationException>(borderless);
		Assert.Contains("A4", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenARollWhenSettingsAreMadeThenItIsItsWidthAsLongAsAPageMayBeWithFiveMillimetreMargins()
	{
		// Act
		PageSettings settings = PageSettings.ForRoll(Length.FromMillimeters(80));

		// Assert
		Assert.True(settings.IsRoll);
		Assert.False(PageSettings.For(MediaSize.A4).IsRoll);
		Assert.False(settings.IsLandscape);
		Assert.Equal(80, settings.Width.Millimeters, 6);
		Assert.Equal(5080, settings.Height.Millimeters, 6);
		Assert.Equal(Edges.All(Length.FromMillimeters(5)), settings.Margins);
		Assert.Equal(Edges.Zero, settings.MinimumMargins);
	}

	[Fact]
	public void GivenARollWhenItsSettingsAreChangedThenItIsStillARoll()
	{
		// Arrange
		PageSettings settings = PageSettings.ForRoll(Length.FromMillimeters(58));

		// Act and Assert
		Assert.True(settings.WithMargins(Length.FromMillimeters(3)).IsRoll);
		Assert.True(settings.Borderless().IsRoll);
		Assert.True(settings.Portrait().IsRoll);
	}

	[Fact]
	public void GivenARollWhenTurnedThenThrowsInvalidOperationException()
	{
		// Arrange
		PageSettings settings = PageSettings.ForRoll(Length.FromMillimeters(80));

		// Act and Assert
		Assert.Throws<InvalidOperationException>(settings.Landscape);
	}

	[Theory]
	[InlineData(-80)]
	[InlineData(0)]
	[InlineData(10)]
	public void GivenARollWithNoRoomBetweenItsMarginsWhenMadeThenItIsRefused(double millimeters)
	{
		// Act
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(() => PageSettings.ForRoll(Length.FromMillimeters(millimeters)));

		// Assert
		Assert.Equal("width", exception.ParamName);
	}

	/// <summary>
	/// Makes a printer's capabilities with margins for A4.
	/// </summary>
	private static PrinterCapabilities Printer(double left, double top, double right, double bottom, bool canPrintBorderless)
	{
		return new PrinterCapabilities
		{
			PrintableAreas =
			[
				new PrintableArea
				{
					Size = MediaSize.A4,
					Margins = new PageMargins { LeftMillimeters = left, TopMillimeters = top, RightMillimeters = right, BottomMillimeters = bottom },
					CanPrintBorderless = canPrintBorderless,
				},
			],
		};
	}
}
