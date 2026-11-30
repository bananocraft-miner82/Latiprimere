using Latiprimere.Ipp.Documents;
using Xunit;

namespace Latiprimere.Ipp.Tests.Documents;

/// <summary>
/// The printer's margins as Latiprimere's own layouts keep them (ADR 0061).
/// </summary>
public sealed class PrinterMarginsLayoutTests
{
	private const double PointsPerMillimetre = 72 / 25.4;

	private const double A4Width = 595.2756;  // A4's width in points

	private const double A4Height = 841.8898; // And its height

	private static readonly MediaSize A4 = Latiprimere.Ipp.Mapping.PwgMediaNames.ToMediaSize("iso_a4_210x297mm")!;

	private static readonly PageMargins Hp = new PageMargins { TopMillimeters = 3.3, BottomMillimeters = 16, LeftMillimeters = 2, RightMillimeters = 3.3 };

	[Fact]
	public void GivenAPortraitPageWhenItsMarginsAreGivenThenEachIsTheLargerOfItsPair()
	{
		// Act
		(double across, double down) = PrinterMarginsLayout.ToPoints(PrinterMarginsLayoutTests.Hp, landscape: false, PrinterMarginsLayoutTests.A4Width, PrinterMarginsLayoutTests.A4Height);

		// Assert
		Assert.Equal(3.3 * PrinterMarginsLayoutTests.PointsPerMillimetre, across, 6);
		Assert.Equal(16 * PrinterMarginsLayoutTests.PointsPerMillimetre, down, 6);
	}

	[Fact]
	public void GivenALandscapePageWhenItsMarginsAreGivenThenTheyAreSwapped()
	{
		// Act
		(double across, double down) = PrinterMarginsLayout.ToPoints(PrinterMarginsLayoutTests.Hp, landscape: true, PrinterMarginsLayoutTests.A4Height, PrinterMarginsLayoutTests.A4Width);

		// Assert
		Assert.Equal(16 * PrinterMarginsLayoutTests.PointsPerMillimetre, across, 6);
		Assert.Equal(3.3 * PrinterMarginsLayoutTests.PointsPerMillimetre, down, 6);
	}

	[Fact]
	public void GivenNoMarginsWhenTheyAreGivenThenBothAreZero()
	{
		// Act
		(double across, double down) = PrinterMarginsLayout.ToPoints(null, landscape: false, PrinterMarginsLayoutTests.A4Width, PrinterMarginsLayoutTests.A4Height);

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

	[Fact]
	public void GivenMarginsLargerThanThePageWhenTheyAreGivenThenEachIsKeptToMostOfThePage()
	{
		// Arrange: 300 mm sides on A4, which would leave nothing to print on
		PageMargins huge = new PageMargins { TopMillimeters = 400, BottomMillimeters = 0, LeftMillimeters = 300, RightMillimeters = 0 };

		// Act
		(double across, double down) = PrinterMarginsLayout.ToPoints(huge, landscape: false, PrinterMarginsLayoutTests.A4Width, PrinterMarginsLayoutTests.A4Height);

		// Assert
		Assert.Equal(PrinterMarginsLayoutTests.A4Width * PrinterMarginsLayout.MostOfPage, across, 6);
		Assert.Equal(PrinterMarginsLayoutTests.A4Height * PrinterMarginsLayout.MostOfPage, down, 6);
	}

	[Fact]
	public void GivenMarginsThatArentNumbersWhenTheyAreGivenThenTheyAreZero()
	{
		// Arrange
		PageMargins broken = new PageMargins { TopMillimeters = double.NaN, BottomMillimeters = -5, LeftMillimeters = double.PositiveInfinity, RightMillimeters = -1 };

		// Act
		(double across, double down) = PrinterMarginsLayout.ToPoints(broken, landscape: false, PrinterMarginsLayoutTests.A4Width, PrinterMarginsLayoutTests.A4Height);

		// Assert
		Assert.Equal(0, across);
		Assert.Equal(0, down);
	}

	[Theory]
	[InlineData(3.3, 16, 3.3, 3.3, true)]     // The HP's
	[InlineData(0, 0, 0, 0, true)]            // Borderless
	[InlineData(0, 0, 105, 105, false)]       // Sides that meet
	[InlineData(150, 150, 3, 3, false)]       // Ends that cross
	[InlineData(0, 0, 209, 0, true)]          // Wide, but leaving a millimetre
	[InlineData(-1, 3, 3, 3, false)]          // Negative
	[InlineData(double.NaN, 3, 3, 3, false)]  // Not a number
	public void GivenMarginsWhenCheckedAgainstA4ThenTheyLeaveRoomOnlyWithSomePaperBetweenEachPair(double top, double bottom, double left, double right, bool leavesRoom)
	{
		// Arrange: A4 is 210 by 297 mm
		PageMargins margins = new PageMargins { TopMillimeters = top, BottomMillimeters = bottom, LeftMillimeters = left, RightMillimeters = right };

		// Act
		bool result = PrinterMarginsLayout.LeavesRoom(margins, PrinterMarginsLayoutTests.A4);

		// Assert
		Assert.Equal(leavesRoom, result);
	}

	[Fact]
	public void GivenMarginsLargerThanThePaperWhenTextIsLaidOutThenLinesStillHoldSeveralCharacters()
	{
		// Arrange: 300 mm sides, which once left one character a line and one line a page
		PageMargins huge = new PageMargins { TopMillimeters = 300, BottomMillimeters = 300, LeftMillimeters = 300, RightMillimeters = 300 };

		// Act
		(MemoryStream pdf, bool _) = TextDocumentConverter.ToPdf(PrintContent.FromText("Hello, world"), PrinterMarginsLayoutTests.A4, PrintOptions.Default, huge);

		// Assert: a tenth of A4's width is left, 9 columns, so it wraps at the space onto a second line of the page
		using (pdf)
		{
			IReadOnlyList<(double X, double Y, string Text)> page = Assert.Single(PdfTextLines.Read(pdf.ToArray()));
			Assert.Equal(["Hello,", "world"], page.Select(line => line.Text));
		}
	}
}
