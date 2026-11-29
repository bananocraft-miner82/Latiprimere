using Latiprimere.Abstractions.Tests.Fakes;
using Xunit;

namespace Latiprimere.Abstractions.Tests;

public sealed class PrintableAreaTests
{
	private static readonly MediaSize A4 = new MediaSize { Name = "iso_a4_210x297mm", DisplayName = "A4", WidthMillimeters = 210, HeightMillimeters = 297 };

	private static readonly MediaSize Photo = new MediaSize { Name = "na_index-4x6_4x6in", DisplayName = "4x6", WidthMillimeters = 101.6, HeightMillimeters = 152.4 };

	private static readonly PageMargins Office = new PageMargins { TopMillimeters = 3.3, BottomMillimeters = 16, LeftMillimeters = 3.3, RightMillimeters = 3.3 };

	[Fact]
	public void GivenNewCapabilitiesWhenPrintableAreasAreReadThenThereAreNone()
	{
		// Arrange
		PrinterCapabilities capabilities = new PrinterCapabilities();

		// Act
		IReadOnlyList<PrintableArea> areas = capabilities.PrintableAreas;

		// Assert: empty means the print system didn't say
		Assert.Empty(areas);
	}

	[Fact]
	public void GivenNoMarginsWhenReadThenEverySideIsZero()
	{
		// Arrange
		PageMargins margins = PageMargins.None;

		// Act and assert
		Assert.Equal(0, margins.TopMillimeters);
		Assert.Equal(0, margins.BottomMillimeters);
		Assert.Equal(0, margins.LeftMillimeters);
		Assert.Equal(0, margins.RightMillimeters);
	}

	[Fact]
	public void GivenASizeWithADriversOwnNameWhenItsAreaIsFoundThenItIsMatchedByItsPwgName()
	{
		// Arrange: the same paper, named otherwise by another driver
		PrinterCapabilities capabilities = PrintableAreaTests.CreateCapabilities();
		MediaSize asked = PrintableAreaTests.A4 with { DisplayName = "A4 210 x 297 mm" };

		// Act
		PrintableArea? area = capabilities.FindPrintableArea(asked);

		// Assert
		Assert.NotNull(area);
		Assert.Equal(PrintableAreaTests.Office, area.Margins);
		Assert.False(area.CanPrintBorderless);
	}

	[Fact]
	public void GivenASizeWithoutAnAreaWhenItsAreaIsFoundThenItIsNull()
	{
		// Arrange
		PrinterCapabilities capabilities = PrintableAreaTests.CreateCapabilities();

		// Act
		PrintableArea? area = capabilities.FindPrintableArea(MediaSize.Custom(50, 30));

		// Assert
		Assert.Null(area);
	}

	[Fact]
	public void GivenNoSizeWhenAnAreaIsFoundThenThrowsArgumentNull()
	{
		// Arrange
		PrinterCapabilities capabilities = PrintableAreaTests.CreateCapabilities();

		// Act
		Action find = () => capabilities.FindPrintableArea(null!);

		// Assert
		Assert.Throws<ArgumentNullException>(find);
	}

	[Fact]
	public async Task GivenAPrinterWrittenForAnEarlierVersionWhenASizesAreaIsReadThenItComesFromItsCapabilities()
	{
		// Arrange
		IPrinter printer = new MinimalPrinter { Capabilities = PrintableAreaTests.CreateCapabilities() };

		// Act
		PrintableArea? area = await printer.GetPrintableAreaAsync(PrintableAreaTests.Photo, TestContext.Current.CancellationToken);

		// Assert
		Assert.NotNull(area);
		Assert.Equal(PageMargins.None, area.Margins);
		Assert.True(area.CanPrintBorderless);
	}

	[Fact]
	public async Task GivenAPrinterWrittenForAnEarlierVersionWhenASizeItDoesntListIsReadThenItIsNull()
	{
		// Arrange
		IPrinter printer = new MinimalPrinter();

		// Act
		PrintableArea? area = await printer.GetPrintableAreaAsync(PrintableAreaTests.A4, TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(area);
	}

	[Fact]
	public async Task GivenNoSizeWhenAnAreaIsReadThenThrowsArgumentNull()
	{
		// Arrange
		IPrinter printer = new MinimalPrinter();

		// Act
		Func<Task> read = () => printer.GetPrintableAreaAsync(null!, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<ArgumentNullException>(read);
	}

	[Fact]
	public void GivenDefaultOptionsWhenBorderlessIsReadThenItIsOff()
	{
		// Arrange
		PrintOptions options = PrintOptions.Default;

		// Act and assert
		Assert.False(options.Borderless);
	}

	/// <summary>
	/// Creates capabilities with A4 in an office's margins and a photo size that prints to the edge.
	/// </summary>
	/// <returns>The capabilities.</returns>
	private static PrinterCapabilities CreateCapabilities()
	{
		return new PrinterCapabilities
		{
			MediaSizes     = [PrintableAreaTests.A4, PrintableAreaTests.Photo],
			PrintableAreas =
			[
				new PrintableArea { Size = PrintableAreaTests.A4, Margins = PrintableAreaTests.Office },
				new PrintableArea { Size = PrintableAreaTests.Photo, Margins = PageMargins.None, CanPrintBorderless = true }
			]
		};
	}
}
