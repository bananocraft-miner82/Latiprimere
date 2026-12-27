using System.Globalization;
using System.IO.Compression;
using System.Text;
using Xunit;

namespace Latiprimere.Documents.Commands.Tests;

public sealed class ZplLabelTests
{
	[Theory]
	[InlineData(96, false)]
	[InlineData(97, true)]
	public void GivenPdf417DataInOneColumnWhenAddedThenOnlyWhatNinetyRowsHoldIsTaken(int length, bool isRefused)
	{
		// Arrange — one column of at most 90 rows, less 8 codewords for security level 2 (provided by InlineData above)
		ZplLabel label = new ZplLabel();
		string data = new string('x', length);

		// Act
		Exception? refused = Record.Exception(() => label.Pdf417(10, 10, data, columns: 1));

		// Assert
		Assert.Equal(isRefused, refused is ArgumentException);
		Assert.Equal(isRefused, refused is not null);
	}

	[Fact]
	public void GivenAnEmptyLabelWhenWrittenThenItIsStartAndEndWithUtf8Chosen()
	{
		// Arrange
		ZplLabel label = new ZplLabel();

		// Act
		string zpl = ZplLabelTests.Ascii(label.ToArray());

		// Assert
		Assert.Equal("^XA\n^CI28\n^XZ\n", zpl);
	}

	[Fact]
	public void GivenASizeInMillimetresWhenWrittenThenTheWidthAndLengthAreInDotsAtTheResolution()
	{
		// Arrange — 100 × 150 mm at 203 dpi is 799.2 × 1198.8 dots; the home is moved
		ZplLabel label = new ZplLabel(new ZplLabelSettings { WidthMillimeters = 100, LengthMillimeters = 150, HomeX = 5, HomeY = 7 });

		// Act
		string zpl = ZplLabelTests.Ascii(label.ToArray());

		// Assert
		Assert.Equal(799, label.WidthDots);
		Assert.Equal(1199, label.LengthDots);
		Assert.Equal("^XA\n^CI28\n^PW799\n^LL1199\n^LH5,7\n^XZ\n", zpl);
	}

	[Fact]
	public void GivenASizeInDotsAndMillimetresWhenMadeThenItIsRefused()
	{
		// Arrange
		ZplLabelSettings settings = new ZplLabelSettings { WidthDots = 400, WidthMillimeters = 50 };

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => new ZplLabel(settings));

		// Assert
		Assert.Equal("settings", exception.ParamName);
	}

	[Theory]
	[InlineData(300, 25.4, 300)]
	[InlineData(203, 10, 80)]
	[InlineData(600, 1, 24)]
	public void GivenMillimetresWhenConvertedThenTheyAreDotsRounded(int dpi, double millimeters, int expected)
	{
		// Arrange
		ZplLabel label = new ZplLabel(new ZplLabelSettings { Dpi = dpi });

		// Act
		int dots = label.Dots(millimeters);

		// Assert
		Assert.Equal(expected, dots);
	}

	[Fact]
	public void GivenTextWhenAddedThenItIsAFieldWithItsFont()
	{
		// Arrange
		ZplLabel label = new ZplLabel();

		// Act
		label
			.Text(10, 20, "Hello", ZplFont.Scalable(30))
			.Text(10, 60, "Turned", ZplFont.Builtin('D'), ZplRotation.Rotated90, reverse: true)
			.Text(10, 90, "Stored", ZplFont.Stored("E:ARIAL.TTF", 40, 30));

		// Assert
		Assert.Equal
		(
			"^XA\n^CI28\n" +
			"^FO10,20^A0N,30,30^FDHello^FS\n" +
			"^FO10,60^FR^ADR^FDTurned^FS\n" +
			"^FO10,90^A@N,40,30,E:ARIAL.TTF^FDStored^FS\n" +
			"^XZ\n",
			ZplLabelTests.Ascii(label.ToArray())
		);
	}

	[Fact]
	public void GivenTextWithCaretsTildesAndUnderscoresWhenAddedThenTheyAreEscapedInHexadecimal()
	{
		// Arrange
		ZplLabel label = new ZplLabel();

		// Act
		label.Text(0, 0, "a^b~c_d", ZplFont.Scalable(20));

		// Assert
		Assert.Contains("^FH_^FDa_5Eb_7Ec_5Fd^FS\n", ZplLabelTests.Ascii(label.ToArray()), StringComparison.Ordinal);
	}

	[Fact]
	public void GivenTextOutsideAsciiWhenAddedInUtf8ThenItIsWrittenAsUtf8()
	{
		// Arrange
		ZplLabel label = new ZplLabel();

		// Act
		label.Text(0, 0, "Café €5", ZplFont.Scalable(20));

		// Assert
		byte[] expected = Encoding.UTF8.GetBytes("^FDCafé €5^FS");
		Assert.True(label.ToArray().AsSpan().IndexOf(expected) >= 0);
	}

	[Theory]
	[InlineData(ZplEncoding.Cp850, "^CI13", 0x82)]
	[InlineData(ZplEncoding.Windows1252, "^CI27", 0xE9)]
	public void GivenASingleByteEncodingWhenTextIsAddedThenTheLabelChoosesItAndTheTextIsInIt(ZplEncoding encoding, string command, int eAcute)
	{
		// Arrange
		ZplLabel label = new ZplLabel(new ZplLabelSettings { Encoding = encoding });

		// Act
		label.Text(0, 0, "é", ZplFont.Scalable(20));

		// Assert
		byte[] zpl = label.ToArray();
		Assert.StartsWith("^XA\n" + command + "\n", ZplLabelTests.Ascii(zpl), StringComparison.Ordinal);
		Assert.True(zpl.AsSpan().IndexOf([(byte)'^', (byte)'F', (byte)'D', (byte)eAcute, (byte)'^']) >= 0);
	}

	[Fact]
	public void GivenACharacterTheEncodingLacksWhenTextIsAddedThenItIsRefused()
	{
		// Arrange
		ZplLabel label = new ZplLabel(new ZplLabelSettings { Encoding = ZplEncoding.Cp850 });

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => label.Text(0, 0, "€", ZplFont.Scalable(20)));

		// Assert
		Assert.Equal("text", exception.ParamName);
		Assert.Contains("U+20AC", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("line\nbreak")]
	[InlineData("tab\there")]
	[InlineData("bell\u0007")]
	public void GivenAControlCharacterWhenTextIsAddedThenItIsRefused(string text)
	{
		// Arrange
		ZplLabel label = new ZplLabel();

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => label.Text(0, 0, text, ZplFont.Scalable(20)));

		// Assert
		Assert.Equal("text", exception.ParamName);
	}

	[Fact]
	public void GivenATextBlockWithLineBreaksAndBackslashesWhenAddedThenTheyAreFieldBlockCodes()
	{
		// Arrange
		ZplLabel label = new ZplLabel();

		// Act
		label.TextBlock(10, 10, 400, 3, "One\nTwo\\", ZplFont.Scalable(25), ZplTextAlignment.Center, lineSpacingDots: 4);

		// Assert
		Assert.Contains("^FO10,10^A0N,25,25^FB400,3,4,C,0^FDOne\\&Two\\\\^FS\n", ZplLabelTests.Ascii(label.ToArray()), StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(812, 0, "x")]
	[InlineData(0, 1218, "y")]
	public void GivenAFieldOffTheLabelWhenAddedThenItIsRefused(int x, int y, string paramName)
	{
		// Arrange
		ZplLabel label = new ZplLabel(new ZplLabelSettings { WidthDots = 812, LengthDots = 1218 });

		// Act
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(() => label.Box(x, y, 10, 10));

		// Assert
		Assert.Equal(paramName, exception.ParamName);
	}

	[Fact]
	public void GivenShapesWhenAddedThenTheyAreGraphicCommands()
	{
		// Arrange
		ZplLabel label = new ZplLabel();

		// Act
		label
			.Box(0, 0, 100, 50, 3, ZplColor.Black, rounding: 2)
			.Line(0, 60, 200, 3)
			.Circle(10, 70, 40, 2, ZplColor.White)
			.Ellipse(60, 70, 80, 40);

		// Assert
		Assert.Equal
		(
			"^XA\n^CI28\n" +
			"^FO0,0^GB100,50,3,B,2^FS\n" +
			"^FO0,60^GB200,3,3,B,0^FS\n" +
			"^FO10,70^GC40,2,W^FS\n" +
			"^FO60,70^GE80,40,1,B^FS\n" +
			"^XZ\n",
			ZplLabelTests.Ascii(label.ToArray())
		);
	}

	[Fact]
	public void GivenLinearBarcodesWhenAddedThenEachIsItsCommandWithTheBarWidth()
	{
		// Arrange
		ZplLabel label = new ZplLabel();
		ZplBarcodeOptions options = new ZplBarcodeOptions { ModuleWidthDots = 3, WideToNarrowRatio = 2.5, Rotation = ZplRotation.Rotated270, PrintText = false };

		// Act
		label
			.Code128(10, 10, "ABC-123", 100)
			.Code39(10, 150, "CODE39", 80, options)
			.Ean13(10, 300, "4006381333931", 80)
			.Ean8(10, 400, "96385074", 80)
			.UpcA(10, 500, "036000291452", 80)
			.Interleaved2Of5(10, 600, "1234", 80);

		// Assert — EAN and UPC lose their check digits, which the printer adds
		Assert.Equal
		(
			"^XA\n^CI28\n" +
			"^FO10,10^BY2,3.0^BCN,100,Y,N,N,A^FDABC-123^FS\n" +
			"^FO10,150^BY3,2.5^B3B,N,80,N,N^FDCODE39^FS\n" +
			"^FO10,300^BY2,3.0^BEN,80,Y,N^FD400638133393^FS\n" +
			"^FO10,400^BY2,3.0^B8N,80,Y,N^FD9638507^FS\n" +
			"^FO10,500^BY2,3.0^BUN,80,Y,N,Y^FD03600029145^FS\n" +
			"^FO10,600^BY2,3.0^B2N,80,Y,N,N^FD1234^FS\n" +
			"^XZ\n",
			ZplLabelTests.Ascii(label.ToArray())
		);
	}

	[Fact]
	public void GivenCode128WithACaretWhenAddedThenItIsEscaped()
	{
		// Arrange
		ZplLabel label = new ZplLabel();

		// Act
		label.Code128(0, 0, "A^B", 50);

		// Assert
		Assert.Contains("^BCN,50,Y,N,N,A^FH_^FDA_5EB^FS", ZplLabelTests.Ascii(label.ToArray()), StringComparison.Ordinal);
	}

	[Fact]
	public void GivenTwoDimensionalSymbolsWhenAddedThenEachIsItsCommand()
	{
		// Arrange
		ZplLabel label = new ZplLabel();

		// Act
		label
			.QrCode(10, 10, "https://example.com/a", magnification: 5, QrErrorCorrection.High)
			.DataMatrix(10, 200, "LOT 42", moduleDots: 8)
			.Pdf417(10, 400, "Shipment 7", rowHeightDots: 6, securityLevel: 3, columns: 4, moduleWidthDots: 3)
			.Pdf417(10, 600, "No columns");

		// Assert
		Assert.Equal
		(
			"^XA\n^CI28\n" +
			"^FO10,10^BQN,2,5^FDHA,https://example.com/a^FS\n" +
			"^FO10,200^BXN,8,200^FDLOT 42^FS\n" +
			"^FO10,400^BY3^B7N,6,3,4^FDShipment 7^FS\n" +
			"^FO10,600^BY2^B7N,10,2^FDNo columns^FS\n" +
			"^XZ\n",
			ZplLabelTests.Ascii(label.ToArray())
		);
	}

	[Fact]
	public void GivenAQrCodeTooLongForItsErrorCorrectionWhenAddedThenItIsRefused()
	{
		// Arrange — High holds 1,273 bytes
		ZplLabel label = new ZplLabel();
		string data = new string('a', 1274);

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => label.QrCode(0, 0, data, errorCorrection: QrErrorCorrection.High));

		// Assert
		Assert.Equal("data", exception.ParamName);
		Assert.Contains("1273", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAnImageWhenAddedInZ64ThenItDecodesToTheRowsWithItsCrc()
	{
		// Arrange — 12 × 3: a byte and a half in each row
		MonochromeImage image = MonochromeImage.FromPackedRows([0xFF, 0xF0, 0x81, 0x00, 0x00, 0x10], 12, 3);
		ZplLabel label = new ZplLabel();

		// Act
		label.Image(5, 6, image);

		// Assert
		string zpl = ZplLabelTests.Ascii(label.ToArray());
		string prefix = "^FO5,6^GFA,6,6,2,:Z64:";
		int start = zpl.IndexOf(prefix, StringComparison.Ordinal);
		Assert.True(start >= 0, zpl);

		string rest = zpl[(start + prefix.Length)..];
		string field = rest[..rest.IndexOf("^FS", StringComparison.Ordinal)];
		string base64 = field[..field.LastIndexOf(':')];
		string crc = field[(field.LastIndexOf(':') + 1)..];

		Assert.Equal(ZplLabelTests.Crc16Xmodem(Encoding.ASCII.GetBytes(base64)).ToString("X4", CultureInfo.InvariantCulture), crc);
		Assert.Equal(new byte[] { 0xFF, 0xF0, 0x81, 0x00, 0x00, 0x10 }, ZplLabelTests.Inflate(Convert.FromBase64String(base64)));
	}

	[Fact]
	public void GivenAnImageWhenAddedInHexThenItIsTheRowsInHexadecimal()
	{
		// Arrange
		MonochromeImage image = MonochromeImage.FromPackedRows([0xA5, 0x0F], 8, 2);
		ZplLabel label = new ZplLabel(new ZplLabelSettings { ImageEncoding = ZplImageEncoding.Hex });

		// Act
		label.Image(0, 0, image);

		// Assert
		Assert.Contains("^FO0,0^GFA,2,2,1,A50F^FS\n", ZplLabelTests.Ascii(label.ToArray()), StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(813, 1, ZplImageEncoding.Z64)]
	[InlineData(814, 2, ZplImageEncoding.Z64)]
	[InlineData(814, 2, ZplImageEncoding.Hex)]
	[InlineData(2000, 3, ZplImageEncoding.Z64)]
	public void GivenAnImageOverTheBytesAGraphicTakesWhenAddedThenItIsSeveralOneUnderAnother(int height, int expected, ZplImageEncoding encoding)
	{
		// Arrange — 123 bytes a row, so 813 rows are 99,999 bytes, the most one takes
		byte[] rows = new byte[123 * height];
		new Random(4711).NextBytes(rows);
		MonochromeImage image = MonochromeImage.FromPackedRows(rows, 123 * 8, height);
		ZplLabel label = new ZplLabel(new ZplLabelSettings { ImageEncoding = encoding });

		// Act
		label.Image(16, 7, image);

		// Assert
		byte[] zpl = label.ToArray();
		List<(int X, int Y, int BytesPerRow, byte[] Rows)> graphics = ZplGraphics.Read(zpl);
		Assert.Equal(Enumerable.Range(0, expected).Select(index => (16, 7 + (index * 813))), graphics.Select(graphic => (graphic.X, graphic.Y)));
		Assert.Equal(rows, graphics.SelectMany(graphic => graphic.Rows));
	}

	[Theory]
	[InlineData(813, 1)]
	[InlineData(814, 2)]
	public void GivenAnImageLongerThanItsLabelWhenAddedThenNoPartOfItStartsPastTheEnd(int lengthDots, int expected)
	{
		// Arrange
		MonochromeImage image = MonochromeImage.FromPackedRows(new byte[123 * 2000], 123 * 8, 2000);
		ZplLabel label = new ZplLabel(new ZplLabelSettings { LengthDots = lengthDots });

		// Act
		label.Image(0, 0, image);

		// Assert
		Assert.Equal(expected, ZplGraphics.Read(label.ToArray()).Count);
	}

	[Fact]
	public void GivenAnImageWithARowOverTheBytesAGraphicTakesWhenAddedThenItIsRefused()
	{
		// Arrange
		MonochromeImage image = MonochromeImage.FromPackedRows(new byte[100_000], 800_000, 1);

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => new ZplLabel().Image(0, 0, image));

		// Assert
		Assert.Equal("image", exception.ParamName);
	}

	[Fact]
	public void GivenCopiesWhenWrittenThenTheQuantityComesBeforeTheEnd()
	{
		// Arrange
		ZplLabel label = new ZplLabel().Raw("~SD20");

		// Act
		string zpl = ZplLabelTests.Ascii(label.ToArray(copies: 3));

		// Assert
		Assert.Equal("^XA\n^CI28\n~SD20\n^PQ3\n^XZ\n", zpl);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(100_000_000)]
	public void GivenCopiesOutOfRangeWhenWrittenThenTheyAreRefused(int copies)
	{
		// Arrange
		ZplLabel label = new ZplLabel();

		// Act
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(() => label.ToArray(copies));

		// Assert
		Assert.Equal("copies", exception.ParamName);
	}

	[Fact]
	public void GivenTwoLabelsWhenCombinedThenTheContentIsOneAfterTheOther()
	{
		// Arrange
		ZplLabel first = new ZplLabel().Text(0, 0, "1", ZplFont.Scalable(20));
		ZplLabel second = new ZplLabel().Text(0, 0, "2", ZplFont.Scalable(20));

		// Act
		PrintContent content = ZplLabel.Combine([first, second]);

		// Assert
		using MemoryStream copy = new MemoryStream();
		content.Content.CopyTo(copy);
		Assert.Equal([.. first.ToArray(), .. second.ToArray()], copy.ToArray());
	}

	[Fact]
	public void GivenTwoLabelsWhenCombinedWithCopiesThenEachHasTheQuantity()
	{
		// Arrange
		ZplLabel first = new ZplLabel().Text(0, 0, "1", ZplFont.Scalable(20));
		ZplLabel second = new ZplLabel().Text(0, 0, "2", ZplFont.Scalable(20));

		// Act
		PrintContent content = ZplLabel.Combine([first, second], copies: 3);

		// Assert
		using MemoryStream copy = new MemoryStream();
		content.Content.CopyTo(copy);
		Assert.Equal([.. first.ToArray(copies: 3), .. second.ToArray(copies: 3)], copy.ToArray());
	}

	[Theory]
	[InlineData(0)]
	[InlineData(100_000_000)]
	public void GivenCopiesOutOfRangeWhenCombinedThenTheyAreRefused(int copies)
	{
		// Act
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(() => ZplLabel.Combine([], copies));

		// Assert
		Assert.Equal("copies", exception.ParamName);
	}

	[Fact]
	public void GivenALabelWhenMadeIntoContentThenItIsRawAndSeekable()
	{
		// Arrange
		ZplLabel label = new ZplLabel().Text(0, 0, "x", ZplFont.Scalable(20));

		// Act
		PrintContent content = label.ToPrintContent(copies: 2);

		// Assert
		Assert.True(content.Content.CanSeek);
		using MemoryStream copy = new MemoryStream();
		content.Content.CopyTo(copy);
		Assert.Equal(label.ToArray(copies: 2), copy.ToArray());
	}

	[Theory]
	[InlineData('a')]
	[InlineData('!')]
	public void GivenAFontNameThatIsNotALetterOrDigitWhenMadeThenItIsRefused(char name)
	{
		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => ZplFont.Builtin(name));

		// Assert
		Assert.Equal("name", exception.ParamName);
	}

	[Theory]
	[InlineData("ARIAL.TTF")]
	[InlineData("E:MY FONT.TTF")]
	[InlineData("E:A^B.TTF")]
	[InlineData("E:")]
	public void GivenAStoredFontFileZplCannotNameWhenMadeThenItIsRefused(string fileName)
	{
		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => ZplFont.Stored(fileName, 30));

		// Assert
		Assert.Equal("fileName", exception.ParamName);
	}

	[Fact]
	public void GivenKnownDataWhenItsCrcIsWorkedOutThenItIsXmodems()
	{
		// Act — the standard check value of CRC-16/XMODEM
		ushort crc = ZplLabel.Crc16("123456789"u8);

		// Assert
		Assert.Equal(0x31C3, crc);
	}

	/// <summary>
	/// Reads commands as ASCII text.
	/// </summary>
	/// <param name="bytes">The commands.</param>
	/// <returns>The text.</returns>
	private static string Ascii(byte[] bytes)
	{
		return Encoding.ASCII.GetString(bytes);
	}

	/// <summary>
	/// CRC-16/XMODEM, written apart from the builder's.
	/// </summary>
	/// <param name="data">The data.</param>
	/// <returns>The CRC.</returns>
	private static ushort Crc16Xmodem(byte[] data)
	{
		ushort crc = 0;

		foreach (byte value in data)
		{
			for (int bit = 7; bit >= 0; bit--)
			{
				bool feedback = (((crc >> 15) ^ (value >> bit)) & 1) != 0;
				crc = (ushort)(crc << 1);

				if (feedback)
				{
					crc ^= 0x1021;
				}
			}
		}

		return crc;
	}

	/// <summary>
	/// Decompresses zlib data.
	/// </summary>
	/// <param name="data">The data.</param>
	/// <returns>What it decompresses to.</returns>
	private static byte[] Inflate(byte[] data)
	{
		using ZLibStream inflater = new ZLibStream(new MemoryStream(data), CompressionMode.Decompress);
		using MemoryStream output = new MemoryStream();
		inflater.CopyTo(output);

		return output.ToArray();
	}
}
