using Latiprimere.Ipp.Documents;
using Xunit;

namespace Latiprimere.Ipp.Tests.Documents;

/// <summary>
/// The printer's margins as Latiprimere's own layouts keep them (ADR 0061).
/// </summary>
public sealed class PrinterMarginsLayoutTests
{
	private const double PointsPerMillimetre = 72 / 25.4;

	private static readonly PageMargins Hp = new PageMargins { TopMillimeters = 3.3, BottomMillimeters = 16, LeftMillimeters = 2, RightMillimeters = 3.3 };

	[Fact]
	public void GivenAPortraitPageWhenItsMarginsAreGivenThenEachIsTheLargerOfItsPair()
	{
		// Act
		(double across, double down) = PrinterMarginsLayout.ToPoints(PrinterMarginsLayoutTests.Hp, landscape: false);

		// Assert
		Assert.Equal(3.3 * PrinterMarginsLayoutTests.PointsPerMillimetre, across, 6);
		Assert.Equal(16 * PrinterMarginsLayoutTests.PointsPerMillimetre, down, 6);
	}

	[Fact]
	public void GivenALandscapePageWhenItsMarginsAreGivenThenTheyAreSwapped()
	{
		// Act
		(double across, double down) = PrinterMarginsLayout.ToPoints(PrinterMarginsLayoutTests.Hp, landscape: true);

		// Assert
		Assert.Equal(16 * PrinterMarginsLayoutTests.PointsPerMillimetre, across, 6);
		Assert.Equal(3.3 * PrinterMarginsLayoutTests.PointsPerMillimetre, down, 6);
	}

	[Fact]
	public void GivenNoMarginsWhenTheyAreGivenThenBothAreZero()
	{
		// Act
		(double across, double down) = PrinterMarginsLayout.ToPoints(null, landscape: false);

		// Assert
		Assert.Equal(0, across);
		Assert.Equal(0, down);
	}

	[Fact]
	public void GivenMarginsLargerThanHalfAnInchWhenTextIsLaidOutThenFewerRowsFit()
	{
		// Arrange: A4 is 841.89 points tall; 16 mm is 45.35 points
		using MemoryStream stream = new MemoryStream();
		using PdfDocumentWriter pdf = new PdfDocumentWriter(stream);

		// Act
		TextPageWriter usual = new TextPageWriter(pdf, 595.2756, 841.8898);
		TextPageWriter printers = new TextPageWriter(pdf, 595.2756, 841.8898, TextPageWriter.Margin, 16 * PrinterMarginsLayoutTests.PointsPerMillimetre);

		// Assert
		Assert.Equal(64, usual.Rows);
		Assert.Equal(62, printers.Rows);
		Assert.Equal(usual.Columns, printers.Columns);
	}
}
