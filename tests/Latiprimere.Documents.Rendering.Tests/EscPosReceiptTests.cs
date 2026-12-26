using Latiprimere.Documents.Commands;
using Latiprimere.Documents.Commands.Tests;
using Latiprimere.Rendering;
using Xunit;

namespace Latiprimere.Documents.Rendering.Tests;

/// <summary>
/// Documents as ESC/POS receipts (ADR 0090, D4 and D6): the images read back by a reader written apart from the builder,
/// and compared dot for dot with the middle of the page as rendered.
/// </summary>
public sealed class EscPosReceiptTests
{
	[Theory]
	[InlineData(80, 203, 576)]
	[InlineData(58, 203, 384)]
	[InlineData(80, 180, 512)]
	[InlineData(80, 203, 577)]
	[InlineData(60, 203, 576)]
	public void GivenARollWhenMadeIntoAReceiptThenItPrintsTheMiddleOfItsPagesDotForDot(double millimeters, int dpi, int paperWidth)
	{
		// Arrange — paper wider than what is printed by an even and an odd number of dots, and narrower
		Document document = EscPosReceiptTests.CreateDocument(PageSettings.ForRoll(Length.FromMillimeters(millimeters)));
		List<MonochromeImage> pages = EscPosReceiptTests.Render(document, dpi, RasterRotation.None);

		// Act
		EscPosReceipt receipt = document.ToEscPosReceipt(new RecordingRasterizer(), new EscPosSettings { Dpi = dpi, PaperWidthDots = paperWidth });

		// Assert
		Assert.Equal(2, pages.Count);
		EscPosReceiptTests.AssertPrints(pages, receipt, paperWidth);
	}

	[Fact]
	public void GivenAReceiptWhenItIsCutThenTheCutComesAfterThePages()
	{
		// Arrange
		Document document = EscPosReceiptTests.CreateDocument(PageSettings.ForRoll(Length.FromMillimeters(80)));
		byte[] uncut = document.ToEscPosReceipt(new RecordingRasterizer()).ToArray();

		// Act
		byte[] cut = document.ToEscPosReceipt(new RecordingRasterizer()).Cut().ToArray();

		// Assert
		Assert.True(cut.Length > uncut.Length);
		Assert.Equal(uncut, cut[..uncut.Length]);
	}

	[Fact]
	public void GivenAPageOfAFixedSizeWhenMadeIntoAReceiptThenItIsFedWhole()
	{
		// Arrange — 80 × 100 mm, 799 dots down, with something at the top only
		Document document = EscPosReceiptTests.CreateBox(PageSettings.For(MediaSize.Custom(80, 100)).WithMargins(Length.Zero), 100, 20);

		// Act
		byte[] commands = document.ToEscPosReceipt(new RecordingRasterizer()).ToArray();

		// Assert
		Assert.Equal(799, EscPosGraphics.Print(commands, 576)!.Height);
	}

	[Fact]
	public void GivenALandscapePageWhenMadeIntoAReceiptThenItIsTurned()
	{
		// Arrange
		Document document = EscPosReceiptTests.CreateDocument(PageSettings.For(MediaSize.Custom(80, 120)).Landscape());

		// Act
		EscPosReceipt receipt = document.ToEscPosReceipt(new RecordingRasterizer());

		// Assert
		EscPosReceiptTests.AssertPrints(EscPosReceiptTests.Render(document, 203, RasterRotation.Counterclockwise90), receipt, 576);
	}

	[Theory]
	[InlineData(31, 576, false)]
	[InlineData(30, 576, true)]
	[InlineData(31, 577, true)]
	[InlineData(300, 307, false)]
	[InlineData(300, 308, true)]
	public void GivenSomethingInTheEdgesThePrinterCannotPrintWhenMadeIntoAReceiptThenItIsRefused(int left, int width, bool isRefused)
	{
		// Arrange — 639 dots across, of which the printer prints 576 from the 32nd
		Document document = EscPosReceiptTests.CreateBox(PageSettings.ForRoll(Length.FromMillimeters(80)).WithMargins(Length.Zero), left, width);

		// Act
		Exception? exception = Record.Exception(() => document.ToEscPosReceipt(new RecordingRasterizer()));

		// Assert
		Assert.Equal(isRefused, exception is DocumentLayoutException);
		Assert.Equal(isRefused, exception is not null);

		if (isRefused)
		{
			Assert.Contains($"from dot {left + 1} to dot {left + width} of the 639", exception!.Message, StringComparison.Ordinal);
			Assert.Contains("dots 32 to 607", exception.Message, StringComparison.Ordinal);
		}
	}

	[Fact]
	public void GivenWhiteToTheRightWhenMadeIntoAReceiptThenItIsNotSent()
	{
		// Arrange — 40 dots from the 31st the printer prints, so 70 dots, 9 bytes, across
		Document document = EscPosReceiptTests.CreateBox(PageSettings.ForRoll(Length.FromMillimeters(80)).WithMargins(Length.Zero), 61, 40);

		// Act
		byte[] commands = document.ToEscPosReceipt(new RecordingRasterizer()).ToArray();

		// Assert
		Assert.Equal([9, 0, 20, 0], commands[9..13]);
		Assert.Equal((30, 0, 40, 20), Dots.Ink(EscPosGraphics.Print(commands, 576)!));
	}

	[Fact]
	public void GivenABlankRollWhenMadeIntoAReceiptThenThePaperIsFedItsLength()
	{
		// Arrange
		Document document = Document.Create(PageSettings.ForRoll(Length.FromMillimeters(80)).WithMargins(Length.Zero), builder => builder.Content(content => content.Spacer(Length.FromMillimeters(20))));

		// Act
		MonochromeImage? printed = EscPosGraphics.Print(document.ToEscPosReceipt(new RecordingRasterizer()).ToArray(), 576);

		// Assert
		Assert.NotNull(printed);
		Assert.Equal(160, printed.Height);
		Assert.Equal(default, Dots.Ink(printed));
	}

	[Fact]
	public void GivenSettingsOutOfRangeWhenMadeIntoAReceiptThenNothingIsRendered()
	{
		// Arrange
		RecordingRasterizer rasterizer = new RecordingRasterizer();
		Document document = EscPosReceiptTests.CreateDocument(PageSettings.ForRoll(Length.FromMillimeters(80)));

		// Act and Assert
		Assert.Throws<ArgumentOutOfRangeException>(() => document.ToEscPosReceipt(rasterizer, new EscPosSettings { Dpi = 0 }));
		Assert.Empty(rasterizer.Bands);
	}

	/// <summary>
	/// Makes a receipt of two pages.
	/// </summary>
	private static Document CreateDocument(PageSettings page)
	{
		return Document.Create(page, builder =>
		{
			builder.Header(header => header.Text("Corner Café", TextStyle.Default.WithSize(14)));
			builder.Content(content =>
			{
				content.HorizontalLine(Length.FromPoints(1));
				content.Text("Flat white  3.20");
				content.PageBreak();
				content.QrCode("https://example.com/receipts/1042", moduleWidth: Length.FromMillimeters(0.8));
			});
			builder.Footer(footer => footer.Text("Thank you"));
		});
	}

	/// <summary>
	/// Makes a document with a black box 20 dots tall at its top.
	/// </summary>
	private static Document CreateBox(PageSettings page, int left, int width)
	{
		return Document.Create(page, builder => builder.Content(content => content.Absolute(items => items.At(Dots.Of(left), Length.Zero, Dots.Of(width), Dots.Of(20)).Background(Color.Black).Spacer(Dots.Of(20)))));
	}

	/// <summary>
	/// Renders a document's pages without making them a receipt.
	/// </summary>
	private static List<MonochromeImage> Render(Document document, int dpi, RasterRotation rotation)
	{
		return DocumentRasterizer.Render(DocumentRasterizer.LayOut(document, dpi), new RecordingRasterizer(), rotation, DocumentRasterOptions.Default).ToList();
	}

	/// <summary>
	/// Checks that a receipt prints the middle of pages, one under another, dot for dot.
	/// </summary>
	private static void AssertPrints(List<MonochromeImage> pages, EscPosReceipt receipt, int paperWidth)
	{
		MonochromeImage printed = EscPosGraphics.Print(receipt.ToArray(), paperWidth)!;
		Assert.Equal(pages.Sum(page => page.Height), printed.Height);

		int top = 0;
		int wrong = 0;

		foreach (MonochromeImage page in pages)
		{
			int left = (int)Math.Floor((page.Width - paperWidth) / 2.0);
			Assert.NotEqual(default, Dots.Ink(page));

			for (int y = 0; y < page.Height; y++)
			{
				for (int x = Math.Min(0, left); x < Math.Max(page.Width, left + paperWidth); x++)
				{
					bool expected = x >= 0 && x < page.Width && page.IsBlack(x, y);
					bool actual = x >= left && x < left + paperWidth && printed.IsBlack(x - left, top + y);
					wrong += expected == actual ? 0 : 1;
				}
			}

			top += page.Height;
		}

		Assert.Equal(0, wrong);
	}
}
