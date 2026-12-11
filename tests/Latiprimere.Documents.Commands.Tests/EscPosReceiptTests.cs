using System.Text;
using Xunit;

namespace Latiprimere.Documents.Commands.Tests;

public sealed class EscPosReceiptTests
{
	private const byte Esc = 0x1B;
	private const byte Gs = 0x1D;
	private const byte Lf = 0x0A;

	// What every receipt starts with: reset, then code page 437, Epson's table 0
	private static readonly byte[] Start = [EscPosReceiptTests.Esc, (byte)'@', EscPosReceiptTests.Esc, (byte)'t', 0];

	[Fact]
	public void GivenAnEmptyReceiptWhenWrittenThenItResetsThePrinterAndChoosesTheCodePage()
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt();

		// Act
		byte[] commands = receipt.ToArray();

		// Assert
		Assert.Equal(EscPosReceiptTests.Start, commands);
	}

	[Theory]
	[InlineData(EscPosCodePage.Pc850, 2)]
	[InlineData(EscPosCodePage.Pc858, 19)]
	[InlineData(EscPosCodePage.Pc866, 17)]
	[InlineData(EscPosCodePage.Windows1252, 16)]
	public void GivenACodePageWhenTheReceiptIsMadeThenItsEpsonTableIsChosen(EscPosCodePage codePage, int table)
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt(new EscPosSettings { CodePage = codePage });

		// Act
		byte[] commands = receipt.ToArray();

		// Assert
		Assert.Equal([EscPosReceiptTests.Esc, (byte)'@', EscPosReceiptTests.Esc, (byte)'t', (byte)table], commands);
	}

	[Fact]
	public void GivenTextWhenAddedThenItIsInTheCodePage()
	{
		// Arrange — the euro sign is 0xD5 in code page 858
		EscPosReceipt receipt = new EscPosReceipt(new EscPosSettings { CodePage = EscPosCodePage.Pc858 });

		// Act
		receipt.Line("€5").Text("a\r\nb");

		// Assert
		Assert.Equal([0xD5, (byte)'5', EscPosReceiptTests.Lf, (byte)'a', EscPosReceiptTests.Lf, (byte)'b'], EscPosReceiptTests.Body(receipt, table: 19));
	}

	[Fact]
	public void GivenACharacterTheCodePageLacksWhenTextIsAddedThenItIsRefused()
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt();

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => receipt.Text("€"));

		// Assert
		Assert.Equal("text", exception.ParamName);
		Assert.Contains("U+20AC", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAnUnknownCharacterWhenTextHasOneTheCodePageLacksThenItIsWrittenInstead()
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt(new EscPosSettings { UnknownCharacter = '?' });

		// Act
		receipt.Text("€1");

		// Assert
		Assert.Equal("?1"u8.ToArray(), EscPosReceiptTests.Body(receipt));
	}

	[Theory]
	[InlineData('€')]
	[InlineData('\t')]
	public void GivenAnUnknownCharacterTheCodePageLacksWhenTheReceiptIsMadeThenItIsRefused(char unknown)
	{
		// Arrange
		EscPosSettings settings = new EscPosSettings { UnknownCharacter = unknown };

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => new EscPosReceipt(settings));

		// Assert
		Assert.Equal("settings", exception.ParamName);
	}

	[Theory]
	[InlineData("tab\there")]
	[InlineData("escape\u001B@")]
	public void GivenAControlCharacterWhenTextIsAddedThenItIsRefused(string text)
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt();

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => receipt.Text(text));

		// Assert
		Assert.Equal("text", exception.ParamName);
	}

	[Fact]
	public void GivenStylesWhenSetThenEachIsItsCommand()
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt();

		// Act
		receipt
			.Bold()
			.Underline()
			.Inverse()
			.Size(2, 3)
			.Font(EscPosFont.B)
			.Align(EscPosAlignment.Center)
			.Bold(on: false)
			.Normal();

		// Assert
		Assert.Equal
		(
			[
				EscPosReceiptTests.Esc, (byte)'E', 1,
				EscPosReceiptTests.Esc, (byte)'-', 1,
				EscPosReceiptTests.Gs, (byte)'B', 1,
				EscPosReceiptTests.Gs, (byte)'!', 0x12,
				EscPosReceiptTests.Esc, (byte)'M', 1,
				EscPosReceiptTests.Esc, (byte)'a', 1,
				EscPosReceiptTests.Esc, (byte)'E', 0,
				EscPosReceiptTests.Esc, (byte)'!', 0,
				EscPosReceiptTests.Gs, (byte)'!', 0,
				EscPosReceiptTests.Gs, (byte)'B', 0,
			],
			EscPosReceiptTests.Body(receipt)
		);
	}

	[Fact]
	public void GivenTheFontAndSizeWhenChangedThenTheCharactersOnALineFollow()
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt();

		// Act and Assert
		Assert.Equal(48, receipt.CharactersPerLine);
		Assert.Equal(24, receipt.Size(2, 1).CharactersPerLine);
		Assert.Equal(32, receipt.Font(EscPosFont.B).CharactersPerLine);
		Assert.Equal(48, receipt.Normal().CharactersPerLine);
	}

	[Fact]
	public void GivenTwoColumnsWhenAddedThenTheRightIsAgainstTheEdgeAndTheLeftIsCutToFit()
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt(new EscPosSettings { CharactersPerLine = 20 });

		// Act
		receipt.Columns("Coffee", "3.50").Columns("A very long item name", "12.00");

		// Assert
		Assert.Equal
		(
			"Coffee          3.50\nA very long it 12.00\n",
			Encoding.ASCII.GetString(EscPosReceiptTests.Body(receipt))
		);
	}

	[Fact]
	public void GivenColumnsWhenAddedThenEachIsPaddedToItsWidthAndAlignment()
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt(new EscPosSettings { CharactersPerLine = 24 });
		EscPosColumn[] columns = [new EscPosColumn(10), new EscPosColumn(6, EscPosAlignment.Center), new EscPosColumn(8, EscPosAlignment.Right)];

		// Act
		receipt.Columns(columns, "Tea", "2", "4.00").Columns(columns, "Sandwiches", "1", "12345678901");

		// Assert
		Assert.Equal
		(
			"Tea         2       4.00\nSandwiches  1   12345678\n",
			Encoding.ASCII.GetString(EscPosReceiptTests.Body(receipt))
		);
	}

	[Fact]
	public void GivenColumnsWiderThanTheLineWhenAddedThenTheyAreRefused()
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt().Size(2, 2);

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => receipt.Columns([new EscPosColumn(20), new EscPosColumn(5)], "a", "b"));

		// Assert
		Assert.Equal("columns", exception.ParamName);
		Assert.Contains("25", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("Coffee\nVOID", "2.50", "left")]
	[InlineData("Coffee", "2.50\r\n", "right")]
	public void GivenALineBreakInATwoColumnTextWhenAddedThenItIsRefusedAndNothingIsWritten(string left, string right, string parameter)
	{
		// Arrange — an item name from a database or an order note, which could add a line out of line with the prices
		// (provided by InlineData above)
		EscPosReceipt receipt = new EscPosReceipt(new EscPosSettings { CharactersPerLine = 20 });

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => receipt.Columns(left, right));

		// Assert
		Assert.Equal(parameter, exception.ParamName);
		Assert.Empty(EscPosReceiptTests.Body(receipt));
	}

	[Theory]
	[InlineData("Tea\nVOID")]
	[InlineData("Tea\r")]
	[InlineData("Tea\t")]
	public void GivenAControlCharacterInAColumnTextWhenAddedThenItIsRefusedAndNothingIsWritten(string value)
	{
		// Arrange — the break is past the column's width too, where cutting the text short would have hidden it
		// (provided by InlineData above)
		EscPosReceipt receipt = new EscPosReceipt(new EscPosSettings { CharactersPerLine = 24 });
		EscPosColumn[] columns = [new EscPosColumn(3), new EscPosColumn(8, EscPosAlignment.Right)];

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => receipt.Columns(columns, value, "4.00"));

		// Assert
		Assert.Equal("values", exception.ParamName);
		Assert.Empty(EscPosReceiptTests.Body(receipt));
	}

	[Theory]
	[InlineData(496, false)]
	[InlineData(497, true)]
	public void GivenPdf417DataAtTheHighestErrorCorrectionWhenAddedThenOnlyWhatFitsIsTaken(int length, bool isRefused)
	{
		// Arrange — level 8 spends 512 of the 928 codewords on error correction (provided by InlineData above)
		EscPosReceipt receipt = new EscPosReceipt();
		string data = new string('x', length);

		// Act
		Exception? refused = Record.Exception(() => receipt.Pdf417(data, errorCorrectionLevel: 8));

		// Assert
		Assert.Equal(isRefused, refused is ArgumentException);
		Assert.Equal(isRefused, refused is not null);
	}

	[Fact]
	public void GivenADifferentNumberOfTextsAndColumnsWhenAddedThenTheyAreRefused()
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt();

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => receipt.Columns([new EscPosColumn(10)], "a", "b"));

		// Assert
		Assert.Equal("values", exception.ParamName);
	}

	[Fact]
	public void GivenPaperAndDrawerCommandsWhenAddedThenEachIsItsCommand()
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt();

		// Act
		receipt.Feed(3).Cut().Cut(partial: true).OpenCashDrawer(EscPosDrawerPin.Pin5);

		// Assert
		Assert.Equal
		(
			[
				EscPosReceiptTests.Esc, (byte)'d', 3,
				EscPosReceiptTests.Gs, (byte)'V', 65, 0,
				EscPosReceiptTests.Gs, (byte)'V', 66, 0,
				EscPosReceiptTests.Esc, (byte)'p', 1, 25, 250,
			],
			EscPosReceiptTests.Body(receipt)
		);
	}

	[Fact]
	public void GivenCode128WithABraceWhenAddedThenItIsInCodeSetBWithTheBraceDoubled()
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt();

		// Act
		receipt.Code128("A{1", new EscPosBarcodeOptions { HeightDots = 60, ModuleWidth = 2, TextPosition = EscPosTextPosition.Both });

		// Assert
		Assert.Equal
		(
			[
				EscPosReceiptTests.Gs, (byte)'h', 60,
				EscPosReceiptTests.Gs, (byte)'w', 2,
				EscPosReceiptTests.Gs, (byte)'H', 3,
				EscPosReceiptTests.Gs, (byte)'k', 73, 6, (byte)'{', (byte)'B', (byte)'A', (byte)'{', (byte)'{', (byte)'1',
			],
			EscPosReceiptTests.Body(receipt)
		);
	}

	[Theory]
	[InlineData("ean13", 67, "4006381333931", "400638133393")]
	[InlineData("ean8", 68, "9638507", "9638507")]
	[InlineData("upca", 65, "036000291452", "03600029145")]
	[InlineData("itf", 70, "123456", "123456")]
	[InlineData("code39", 69, "ABC 12", "ABC 12")]
	public void GivenALinearBarcodeWhenAddedThenItIsGsKWithItsSymbology(string symbology, int m, string data, string written)
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt();

		// Act
		_ = symbology switch
		{
			"ean13"  => receipt.Ean13(data),
			"ean8"   => receipt.Ean8(data),
			"upca"   => receipt.UpcA(data),
			"itf"    => receipt.Interleaved2Of5(data),
			_        => receipt.Code39(data),
		};

		// Assert — the defaults: 80 dots high, module 3, text below
		Assert.Equal
		(
			[
				EscPosReceiptTests.Gs, (byte)'h', 80,
				EscPosReceiptTests.Gs, (byte)'w', 3,
				EscPosReceiptTests.Gs, (byte)'H', 2,
				EscPosReceiptTests.Gs, (byte)'k', (byte)m, (byte)written.Length, .. Encoding.ASCII.GetBytes(written),
			],
			EscPosReceiptTests.Body(receipt)
		);
	}

	[Fact]
	public void GivenAQrCodeWhenAddedThenItIsStoredAndPrintedThroughGsK()
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt();

		// Act
		receipt.QrCode("Hi", moduleSize: 5, QrErrorCorrection.Quartile);

		// Assert
		Assert.Equal
		(
			[
				EscPosReceiptTests.Gs, (byte)'(', (byte)'k', 4, 0, 0x31, 0x41, 0x32, 0x00,
				EscPosReceiptTests.Gs, (byte)'(', (byte)'k', 3, 0, 0x31, 0x43, 5,
				EscPosReceiptTests.Gs, (byte)'(', (byte)'k', 3, 0, 0x31, 0x45, 0x32,
				EscPosReceiptTests.Gs, (byte)'(', (byte)'k', 5, 0, 0x31, 0x50, 0x30, (byte)'H', (byte)'i',
				EscPosReceiptTests.Gs, (byte)'(', (byte)'k', 3, 0, 0x31, 0x51, 0x30,
			],
			EscPosReceiptTests.Body(receipt)
		);
	}

	[Fact]
	public void GivenAQrCodeOverTwoHundredAndFiftyFiveBytesWhenAddedThenItsLengthTakesTwoBytes()
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt();
		string data = new string('x', 300);

		// Act
		receipt.QrCode(data);

		// Assert — 303 is 0x012F
		byte[] body = EscPosReceiptTests.Body(receipt);
		ReadOnlySpan<byte> header = [EscPosReceiptTests.Gs, (byte)'(', (byte)'k', 0x2F, 0x01, 0x31, 0x50, 0x30];
		int store = body.AsSpan().IndexOf(header);
		Assert.True(store >= 0);
	}

	[Fact]
	public void GivenAPdf417WhenAddedThenItIsSetStoredAndPrinted()
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt();

		// Act
		receipt.Pdf417("AB", moduleWidth: 2, rowHeight: 4, errorCorrectionLevel: 5, columns: 6);

		// Assert
		Assert.Equal
		(
			[
				EscPosReceiptTests.Gs, (byte)'(', (byte)'k', 3, 0, 0x30, 0x41, 6,
				EscPosReceiptTests.Gs, (byte)'(', (byte)'k', 3, 0, 0x30, 0x42, 0,
				EscPosReceiptTests.Gs, (byte)'(', (byte)'k', 3, 0, 0x30, 0x43, 2,
				EscPosReceiptTests.Gs, (byte)'(', (byte)'k', 3, 0, 0x30, 0x44, 4,
				EscPosReceiptTests.Gs, (byte)'(', (byte)'k', 4, 0, 0x30, 0x45, 0x30, 0x35,
				EscPosReceiptTests.Gs, (byte)'(', (byte)'k', 5, 0, 0x30, 0x50, 0x30, (byte)'A', (byte)'B',
				EscPosReceiptTests.Gs, (byte)'(', (byte)'k', 3, 0, 0x30, 0x51, 0x30,
			],
			EscPosReceiptTests.Body(receipt)
		);
	}

	[Fact]
	public void GivenAnImageTallerThanABandWhenAddedThenItIsSentInBandsOfTwoHundredAndFiftyFiveRows()
	{
		// Arrange — 16 dots wide, 300 rows, each row's bytes its row number
		byte[] rows = new byte[2 * 300];

		for (int y = 0; y < 300; y++)
		{
			rows[y * 2] = (byte)y;
			rows[(y * 2) + 1] = (byte)~y;
		}

		MonochromeImage image = MonochromeImage.FromPackedRows(rows, 16, 300);
		EscPosReceipt receipt = new EscPosReceipt();

		// Act
		receipt.Image(image);

		// Assert
		Assert.Equal
		(
			[
				EscPosReceiptTests.Gs, (byte)'v', (byte)'0', 0, 2, 0, 255, 0, .. rows.AsSpan(0, 2 * 255).ToArray(),
				EscPosReceiptTests.Gs, (byte)'v', (byte)'0', 0, 2, 0, 45, 0, .. rows.AsSpan(2 * 255).ToArray(),
			],
			EscPosReceiptTests.Body(receipt)
		);
	}

	[Fact]
	public void GivenAnImageWiderThanThePaperWhenAddedThenItIsRefused()
	{
		// Arrange
		MonochromeImage image = MonochromeImage.FromPackedRows(new byte[73], 584, 1);
		EscPosReceipt receipt = new EscPosReceipt();

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => receipt.Image(image));

		// Assert
		Assert.Equal("image", exception.ParamName);
	}

	[Fact]
	public void GivenRawCommandsWhenAddedThenTheyGoInAsTheyAre()
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt();

		// Act
		receipt.Raw([EscPosReceiptTests.Esc, (byte)'G', 1]);

		// Assert
		Assert.Equal([EscPosReceiptTests.Esc, (byte)'G', 1], EscPosReceiptTests.Body(receipt));
	}

	[Fact]
	public void GivenAReceiptWhenWrittenOrMadeIntoContentThenEachIsItsCommands()
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt().Line("Thanks").Cut();

		// Act
		using MemoryStream written = new MemoryStream();
		receipt.WriteTo(written);
		PrintContent content = receipt.ToPrintContent();

		// Assert
		using MemoryStream copy = new MemoryStream();
		content.Content.CopyTo(copy);
		Assert.True(content.Content.CanSeek);
		Assert.Equal(receipt.ToArray(), written.ToArray());
		Assert.Equal(receipt.ToArray(), copy.ToArray());
	}

	[Fact]
	public void GivenMillimetresWhenConvertedThenTheyAreDotsAtTheResolution()
	{
		// Arrange
		EscPosReceipt receipt = new EscPosReceipt();

		// Act
		int dots = receipt.Dots(72);

		// Assert — 72 mm at 203 dpi
		Assert.Equal(575, dots);
	}

	/// <summary>
	/// Gives a receipt's commands after the reset and code page that start it.
	/// </summary>
	/// <param name="receipt">The receipt.</param>
	/// <param name="table">The code page's Epson table.</param>
	/// <returns>The rest.</returns>
	private static byte[] Body(EscPosReceipt receipt, byte table = 0)
	{
		byte[] commands = receipt.ToArray();
		Assert.Equal(new byte[] { EscPosReceiptTests.Esc, (byte)'@', EscPosReceiptTests.Esc, (byte)'t', table }, commands[..5]);

		return commands[5..];
	}
}
