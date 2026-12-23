using Latiprimere.Documents.Barcodes;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Tests.Layout;
using Xunit;
using ZXing;
using ZXing.Common;

namespace Latiprimere.Documents.Tests;

/// <summary>
/// Barcodes written as PDF, rendered by PDFium and scanned by ZXing.Net, a reader written apart from the encoders
/// (ADR 0078, D8 and D12): each symbology reads back as its data, QR codes in every error correction level and in
/// sizes from the smallest to the largest, Data Matrix in sizes with one data region and with many, PDF417 at
/// error correction levels from the lowest to the highest, and text beyond ASCII as UTF-8.
/// </summary>
public sealed class BarcodeRenderingTests
{
	private const int Scale = 4; // Pixels a point

	[Theory]
	[InlineData(BarcodeKind.Code128, "Order 4711-a", "Order 4711-a", BarcodeFormat.CODE_128)]
	[InlineData(BarcodeKind.Code128, "AB12345678cd90", "AB12345678cd90", BarcodeFormat.CODE_128)]
	[InlineData(BarcodeKind.Code128, "1234567890", "1234567890", BarcodeFormat.CODE_128)]
	[InlineData(BarcodeKind.Code39, "CODE-39 $/+%.", "CODE-39 $/+%.", BarcodeFormat.CODE_39)]
	[InlineData(BarcodeKind.Ean13, "590123412345", "5901234123457", BarcodeFormat.EAN_13)]
	[InlineData(BarcodeKind.Ean13, "4006381333931", "4006381333931", BarcodeFormat.EAN_13)]
	[InlineData(BarcodeKind.Ean8, "9638507", "96385074", BarcodeFormat.EAN_8)]
	[InlineData(BarcodeKind.UpcA, "03600029145", "036000291452", BarcodeFormat.UPC_A)]
	[InlineData(BarcodeKind.Interleaved2Of5, "12345678", "12345678", BarcodeFormat.ITF)]
	public void GivenALinearBarcodeWhenRenderedAndScannedThenItReadsAsItsData(BarcodeKind kind, string data, string expected, BarcodeFormat format)
	{
		// Act
		Result result = BarcodeRenderingTests.Scan(content => content.Barcode(kind, data, Length.FromMillimeters(15), Length.FromPoints(1)), format);

		// Assert
		Assert.Equal(format, result.BarcodeFormat);
		Assert.Equal(expected, result.Text);
	}

	[Theory]
	[InlineData(QrErrorCorrection.Low)]
	[InlineData(QrErrorCorrection.Medium)]
	[InlineData(QrErrorCorrection.Quartile)]
	[InlineData(QrErrorCorrection.High)]
	public void GivenAQrCodeAtEachErrorCorrectionLevelWhenScannedThenItReadsAsItsData(QrErrorCorrection level)
	{
		// Arrange
		string data = "https://example.com/orders/4711?lang=en";

		// Act
		Result result = BarcodeRenderingTests.Scan(content => content.QrCode(data, level, Length.FromPoints(2)), BarcodeFormat.QR_CODE);

		// Assert
		Assert.Equal(data, result.Text);
		Assert.Equal(BarcodeRenderingTests.LevelName(level), result.ResultMetadata[ResultMetadataType.ERROR_CORRECTION_LEVEL]?.ToString());
	}

	[Theory]
	[InlineData("1", 21)]
	[InlineData("HELLO WORLD 12345", 21)]
	[InlineData("0123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789", 29)]
	[InlineData("caf\u00e9 \u20ac3.20 \u2014 a line long enough for a symbol with version information in it, and more, and more, and more, and more.", 45)]
	public void GivenQrDataOfSomeSizeWhenScannedThenItReadsBackAtTheSizeExpected(string data, int modules)
	{
		// Act
		Result result = BarcodeRenderingTests.Scan(content => content.QrCode(data, QrErrorCorrection.Medium, Length.FromPoints(1)), BarcodeFormat.QR_CODE);

		// Assert
		Assert.Equal(data, result.Text);
		Assert.Equal(modules, BarcodeRenderingTests.Size(result));
	}

	[Fact]
	public void GivenTheMostDataALargestQrCodeHoldsWhenScannedThenItReadsAsItsData()
	{
		// Arrange — version 40 at level L, in byte mode
		string data = new string(Enumerable.Range(0, 2953).Select(index => (char)('a' + (index % 26))).ToArray());

		// Act
		Result result = BarcodeRenderingTests.Scan(content => content.QrCode(data, QrErrorCorrection.Low, Length.FromPoints(1)), BarcodeFormat.QR_CODE, 200);

		// Assert
		Assert.Equal(data, result.Text);
		Assert.Equal(177, BarcodeRenderingTests.Size(result));
	}

	// Data Matrix needs a quiet zone of only a module, but the reader looks for the symbol from the middle of the image,
	// so the page is made the symbol's size with a margin, the symbol in its middle
	[Theory]
	[InlineData("A")]
	[InlineData("Hello, Data Matrix")]
	[InlineData("0123456789 caf\u00e9 and enough more text to need a symbol with four data regions, across and down: 64 by 64 modules or so, maybe larger")]
	public void GivenDataMatrixDataWhenScannedThenItReadsAsItsData(string data)
	{
		// Act
		Result result = BarcodeRenderingTests.ScanDataMatrix(data, 2);

		// Assert
		Assert.Equal(data, result.Text);
	}

	[Fact]
	public void GivenDataForA132By132DataMatrixWhenScannedThenItReadsAsItsData()
	{
		// Arrange — 1,300 letters take a 132 by 132 symbol, of 36 data regions and 8 blocks. The reader can't read the
		// largest, 144 by 144, even of its own making, so BarcodeEncoderTests checks that against its encoder
		string data = new string(Enumerable.Range(0, 1300).Select(index => (char)('A' + (index % 26))).ToArray());

		// Act
		Result result = BarcodeRenderingTests.ScanDataMatrix(data, 1);

		// Assert
		Assert.Equal(data, result.Text);
	}

	[Theory]
	[InlineData(null)]
	[InlineData(0)]
	[InlineData(4)]
	[InlineData(8)]
	public void GivenAPdf417SymbolWhenScannedThenItReadsAsItsData(int? level)
	{
		// Arrange
		string data = "PDF417 caf\u00e9, at an error correction level; 123456";

		// Act
		Result result = BarcodeRenderingTests.Scan(content => content.Pdf417(data, level, moduleWidth: Length.FromPoints(1)), BarcodeFormat.PDF_417);

		// Assert
		Assert.Equal(data, result.Text);
	}

	[Fact]
	public void GivenALongPdf417SymbolWithItsColumnsGivenWhenScannedThenItReadsAsItsData()
	{
		// Arrange — 1,000 bytes in 12 columns
		string data = new string(Enumerable.Range(0, 1000).Select(index => (char)(' ' + (index % 95))).ToArray());

		// Act
		Result result = BarcodeRenderingTests.Scan(content => content.Pdf417(data, 3, 12, Length.FromPoints(1)), BarcodeFormat.PDF_417);

		// Assert
		Assert.Equal(data, result.Text);
	}

	/// <summary>
	/// Renders a Data Matrix symbol in the middle of a page and scans it.
	/// </summary>
	private static Result ScanDataMatrix(string data, double module)
	{
		const double margin = 40;
		double symbol = (DataMatrixEncoder.Encode(data)!.Columns + 2) * module;

		return BarcodeRenderingTests.Scan(content => content.Padding(Length.FromPoints(margin)).DataMatrix(data, Length.FromPoints(module)), BarcodeFormat.DATA_MATRIX, symbol + (2 * margin));
	}

	/// <summary>
	/// Renders a one-page document with a barcode and scans it.
	/// </summary>
	private static Result Scan(Action<VerticalStackBuilder> build, BarcodeFormat format, double size = 400)
	{
		Document document = Document.Create(LaidOut.Page(size, size), builder => builder.Content(build));
		RenderedPage page = RenderedPage.FromPdf(document.ToPdf(), 0, size, size, BarcodeRenderingTests.Scale);
		BarcodeReaderGeneric reader = new BarcodeReaderGeneric
		{
			AutoRotate = false,
			Options = new DecodingOptions { PossibleFormats = [format], TryHarder = true, CharacterSet = "UTF-8" },
		};

		Result? result = reader.Decode(new RGBLuminanceSource(page.ToGrey(), page.Width, page.Height, RGBLuminanceSource.BitmapFormat.Gray8));

		Assert.NotNull(result);

		return result;
	}

	/// <summary>
	/// Gets a QR code's modules a side from where the reader found its finder patterns.
	/// </summary>
	private static int Size(Result result)
	{
		ResultPoint[] points = result.ResultPoints;

		// Bottom left, top left and top right finder centres, 3.5 modules in from each edge; a module is 1 point
		double across = Math.Abs(points[2].X - points[1].X) / BarcodeRenderingTests.Scale;

		return (int)Math.Round(across) + 7;
	}

	/// <summary>
	/// Gets the reader's name for an error correction level.
	/// </summary>
	private static string LevelName(QrErrorCorrection level)
	{
		return level switch
		{
			QrErrorCorrection.Low      => "L",
			QrErrorCorrection.Medium   => "M",
			QrErrorCorrection.Quartile => "Q",
			_                          => "H",
		};
	}
}
