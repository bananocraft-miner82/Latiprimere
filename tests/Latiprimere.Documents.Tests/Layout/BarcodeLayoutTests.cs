using Latiprimere.Documents.Barcodes;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Layout;
using Xunit;

namespace Latiprimere.Documents.Tests.Layout;

/// <summary>
/// Where barcodes are placed and how large (ADR 0078, D8), on a page 300 points wide with no margins: whole modules,
/// the quiet zone clear, fitted to the space without a module width, the human-readable line under linear symbols,
/// and data checked as Latiprimere.Documents.Commands checks it.
/// </summary>
public sealed class BarcodeLayoutTests
{
	private const double Width = 300;  // The page's width, in points
	private const double Height = 400; // Its height, in points

	[Fact]
	public void GivenAnEan13WithAModuleWidthWhenLaidOutThenItsBarsAreWholeModulesInsideItsQuietZone()
	{
		// Act
		PageLayout page = BarcodeLayoutTests.LayOut(content => content.Barcode(BarcodeKind.Ean13, "590123412345", Length.FromPoints(40), Length.FromPoints(2)));

		// Assert — 95 modules between 11 on the left and 7 on the right; the first bar starts after the left quiet zone
		List<FillCommand> bars = LaidOut.Fills(page);
		Assert.Equal(22, bars.Min(bar => bar.X), 9);
		Assert.Equal(22 + (95 * 2), bars.Max(bar => bar.X + bar.Width), 9);
		Assert.All(bars, bar => Assert.Equal(0, (bar.Width / 2) % 1, 9));
		Assert.All(bars, bar => Assert.Equal((0.0, 40.0), (bar.Y, bar.Height)));
		Assert.Equal(["5901234123457"], LaidOut.Texts(page));
	}

	[Fact]
	public void GivenACode128WithoutAModuleWidthWhenLaidOutThenItAndItsQuietZoneFillTheWidth()
	{
		// Act
		PageLayout page = BarcodeLayoutTests.LayOut(content => content.Barcode(BarcodeKind.Code128, "ABC"));
		BarcodeSymbol symbol = LinearEncoder.Code128("ABC");
		double module = BarcodeLayoutTests.Width / (symbol.Columns + 20);

		// Assert
		List<FillCommand> bars = LaidOut.Fills(page);
		Assert.Equal(10 * module, bars.Min(bar => bar.X), 9);
		Assert.Equal(BarcodeLayoutTests.Width - (10 * module), bars.Max(bar => bar.X + bar.Width), 9);
		Assert.Equal(Length.FromMillimeters(15).Points, bars[0].Height, 9);
	}

	[Fact]
	public void GivenALinearBarcodeWithItsTextTurnedOffWhenLaidOutThenNoTextIsDrawnAndWhatFollowsIsUnderItsBars()
	{
		// Act
		PageLayout page = BarcodeLayoutTests.LayOut(content =>
		{
			content.Barcode(BarcodeKind.Code39, "AB-1", Length.FromPoints(30), showText: false);
			content.Text("After");
		});

		// Assert
		Assert.Equal(["After"], LaidOut.Texts(page));
		Assert.Equal(30, LaidOut.Lines(page)[0].Top, 9);
	}

	[Fact]
	public void GivenAQrCodeWhenLaidOutThenItIsSquareWithFourModulesOfQuietZone()
	{
		// Act — "HELLO" is version 1: 21 modules
		PageLayout page = BarcodeLayoutTests.LayOut(content =>
		{
			content.QrCode("HELLO", moduleWidth: Length.FromPoints(3));
			content.Text("After");
		});

		// Assert
		List<FillCommand> modules = LaidOut.Fills(page);
		Assert.Equal(12, modules.Min(module => module.X), 9);
		Assert.Equal(12, modules.Min(module => module.Y), 9);
		Assert.Equal(12 + 63, modules.Max(module => module.X + module.Width), 9);
		Assert.Equal(12 + 63, modules.Max(module => module.Y + module.Height), 9);
		Assert.Equal(29 * 3, LaidOut.Lines(page)[0].Top, 9);
	}

	[Fact]
	public void GivenAPdf417SymbolWhenLaidOutThenEachRowIsThreeModulesTall()
	{
		// Act
		PageLayout page = BarcodeLayoutTests.LayOut(content => content.Pdf417("PDF417", moduleWidth: Length.FromPoints(1)));

		// Assert
		Assert.All(LaidOut.Fills(page), module => Assert.Equal(3, module.Height, 9));
		Assert.Equal(2, LaidOut.Fills(page).Min(module => module.Y), 9);
	}

	[Fact]
	public void GivenAModuleWidthTooLargeForTheSpaceWhenLaidOutThenItSaysHowWide()
	{
		// Act
		DocumentLayoutException exception = Assert.Throws<DocumentLayoutException>(() => BarcodeLayoutTests.LayOut(content => content.Barcode(BarcodeKind.Code128, "TOO WIDE", moduleWidth: Length.FromPoints(5))));

		// Assert
		Assert.Contains("Code 128", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(BarcodeKind.Ean13, "5901234123458", "check digit")]
	[InlineData(BarcodeKind.Ean8, "12345", "digits")]
	[InlineData(BarcodeKind.Interleaved2Of5, "123", "even")]
	[InlineData(BarcodeKind.Code39, "lower", "Code 39")]
	[InlineData(BarcodeKind.Code128, "", "empty")]
	public void GivenDataItsSymbologyCannotTakeWhenTheDocumentIsMadeThenItIsRefusedAsCommandsRefusesIt(BarcodeKind kind, string data, string expected)
	{
		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => BarcodeLayoutTests.LayOut(content => content.Barcode(kind, data)));

		// Assert
		Assert.Contains(expected, exception.Message, StringComparison.OrdinalIgnoreCase);
	}

	[Theory]
	[InlineData(QrErrorCorrection.Low, 2953)]
	[InlineData(QrErrorCorrection.Medium, 2331)]
	[InlineData(QrErrorCorrection.Quartile, 1663)]
	[InlineData(QrErrorCorrection.High, 1273)]
	public void GivenTheMostBytesAQrCodeHoldsWhenEncodedThenItFitsAndOneMoreIsRefused(QrErrorCorrection level, int capacity)
	{
		// Arrange — lower-case letters, so byte mode
		string most = new string('a', capacity);

		// Act
		BarcodeSymbol? symbol = QrEncoder.Encode(most, level);

		// Assert
		Assert.Equal(177, symbol?.Columns);
		Assert.Null(QrEncoder.Encode(most + "a", level));
		Assert.Throws<ArgumentException>(() => BarcodeLayoutTests.LayOut(content => content.QrCode(most + "a", level)));
	}

	[Fact]
	public void GivenAPdf417LevelOutOfRangeWhenTheDocumentIsMadeThenItIsRefused()
	{
		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => BarcodeLayoutTests.LayOut(content => content.Pdf417("X", 9)));

		// Assert
		Assert.Contains("0 to 8", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenPdf417DataOfTenMegabytesWhenTheDocumentIsMadeThenItIsRefusedByItsLengthAlone()
	{
		// Arrange — far past the most a symbol holds, so it is refused before any codeword is built
		string data = new string('a', 10 * 1024 * 1024);

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => BarcodeLayoutTests.LayOut(content => content.Pdf417(data)));

		// Assert
		Assert.Contains("PDF417", exception.Message, StringComparison.Ordinal);
		Assert.Contains("10485760", exception.Message.Replace(",", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
	}

	[Fact]
	public void GivenACode128OfAThousandCharactersWhenTheDocumentIsMadeThenItIsRefused()
	{
		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => BarcodeLayoutTests.LayOut(content => content.Barcode(BarcodeKind.Code128, new string('7', 1_000))));

		// Assert
		Assert.Contains("256", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenEachCode128PatternThenItIsElevenModulesAndTheStopThirteen()
	{
		// Act — each character alone, in code set B
		for (char character = ' '; character <= '~'; character++)
		{
			BarcodeSymbol symbol = LinearEncoder.Code128(character.ToString());

			// Assert — start, the character, the check character, and the stop
			Assert.Equal((11 * 3) + 13, symbol.Columns);
		}
	}

	[Theory]
	[InlineData("12345678", 6)]
	[InlineData("A1234567890", 9)]
	[InlineData("12AB", 6)]
	public void GivenDigitsInCode128WhenEncodedThenSetCPacksThemInPairs(string data, int characters)
	{
		// Act
		BarcodeSymbol symbol = LinearEncoder.Code128(data);

		// Assert — the start, data and check characters, and the 13-module stop
		Assert.Equal((characters * 11) + 13, symbol.Columns);
	}

	/// <summary>
	/// Lays a one-page document out.
	/// </summary>
	private static PageLayout LayOut(Action<VerticalStackBuilder> build)
	{
		Document document = Document.Create(LaidOut.Page(BarcodeLayoutTests.Width, BarcodeLayoutTests.Height), builder => builder.Content(build));

		return Assert.Single(document.Pages);
	}
}
