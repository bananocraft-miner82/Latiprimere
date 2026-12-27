using Latiprimere.Documents.Barcodes;
using Latiprimere.Documents.Commands;
using Latiprimere.Documents.Elements;
using Latiprimere.Rendering;
using Xunit;
using ZXing;
using ZXing.Common;

namespace Latiprimere.Documents.Rendering.Tests;

/// <summary>
/// Barcodes as a printer's dots (ADR 0090, D2 and D8): every module of every symbology the same whole number of dots,
/// wherever the symbol falls, upright and turned, and read by a scanner written apart from the encoders.
/// </summary>
public sealed class BarcodeDotsTests
{
	/// <summary>Gets each symbology with data for it.</summary>
	public static TheoryData<BarcodeKind, string, int> Symbols
	{
		get
		{
			TheoryData<BarcodeKind, string, int> symbols = new TheoryData<BarcodeKind, string, int>();

			foreach (int dpi in new[] { 203, 300, 600 })
			{
				symbols.Add(BarcodeKind.Code128, "ORDER-4711", dpi);
				symbols.Add(BarcodeKind.Code39, "CODE39", dpi);
				symbols.Add(BarcodeKind.Ean13, "590123412345", dpi);
				symbols.Add(BarcodeKind.Ean8, "9638507", dpi);
				symbols.Add(BarcodeKind.UpcA, "03600029145", dpi);
				symbols.Add(BarcodeKind.Interleaved2Of5, "12345678", dpi);
				symbols.Add(BarcodeKind.QrCode, "https://example.com/track/4711", dpi);
				symbols.Add(BarcodeKind.DataMatrix, "Data Matrix 4711", dpi);
				symbols.Add(BarcodeKind.Pdf417, "PDF417 4711", dpi);
			}

			return symbols;
		}
	}

	[Theory]
	[MemberData(nameof(BarcodeDotsTests.Symbols))]
	public void GivenASymbolAnywhereWhenRenderedThenEveryModuleIsTheSameWholeDots(BarcodeKind kind, string data, int dpi)
	{
		// Arrange — off the dots by different parts of one, across and down
		BarcodeElement barcode = new BarcodeElement { Kind = kind, Data = data, ModuleWidth = Dots.Of(3, dpi), Height = Dots.Of(40, dpi), ShowText = false };
		BarcodeSymbol symbol = BarcodeEncoder.Encode(barcode);

		foreach ((double x, double y) in new[] { (0.0, 0.0), (10.5, 7.5), (21.3, 33.8), (40.49, 12.51) })
		{
			foreach (RasterRotation rotation in new[] { RasterRotation.None, RasterRotation.Clockwise90, RasterRotation.Counterclockwise90 })
			{
				// Act
				MonochromeImage image = Dots.Render(page => page.At(Dots.Of(x, dpi), Dots.Of(y, dpi)).Element(barcode), dpi, rotation);

				// Assert
				BarcodeDotsTests.AssertDrawn(symbol, 3, 40, image, rotation);
			}
		}
	}

	[Theory]
	[InlineData(203)]
	[InlineData(300)]
	[InlineData(600)]
	public void GivenOneDotModulesWhenRenderedThenEachIsOneDot(int dpi)
	{
		// Arrange
		BarcodeElement barcode = new BarcodeElement { Kind = BarcodeKind.QrCode, Data = "https://example.com/track/4711", ModuleWidth = Dots.Of(1, dpi) };

		// Act
		MonochromeImage image = Dots.Render(page => page.At(Dots.Of(30.4, dpi), Dots.Of(50.6, dpi)).Element(barcode), dpi);

		// Assert
		BarcodeDotsTests.AssertDrawn(BarcodeEncoder.Encode(barcode), 1, 1, image, RasterRotation.None);
	}

	[Fact]
	public void GivenABarcodeFittedToItsSpaceWhenRenderedThenItsModulesAreTheMostWholeDotsThatFitInTheMiddle()
	{
		// Arrange — 3.4 dots a module would fill the space
		BarcodeElement barcode = new BarcodeElement { Kind = BarcodeKind.Code128, Data = "ORDER-4711", Height = Dots.Of(40), ShowText = false };
		BarcodeSymbol symbol = BarcodeEncoder.Encode(barcode);
		double across = symbol.Columns + symbol.QuietZone.Left + symbol.QuietZone.Right;
		double width = 3.4 * across;

		// Act
		MonochromeImage image = Dots.Render(page => page.At(Dots.Of(20), Dots.Of(20), Dots.Of(width), Dots.Of(40)).Element(barcode));

		// Assert
		BarcodeDotsTests.AssertDrawn(symbol, 3, 40, image, RasterRotation.None);
		Assert.Equal(20 + (width / 2), Dots.Ink(image).Left + (symbol.Columns * 3 / 2.0), 1.0);
	}

	[Theory]
	[InlineData(2.4, 2)]
	[InlineData(2.6, 3)]
	[InlineData(0.3, 1)]
	public void GivenAModuleWidthBetweenDotsWhenRenderedThenItIsTheNearestAtLeastOne(double given, int expected)
	{
		// Arrange
		BarcodeElement barcode = new BarcodeElement { Kind = BarcodeKind.QrCode, Data = "4711", ModuleWidth = Dots.Of(given) };

		// Act
		MonochromeImage image = Dots.Render(page => page.At(Dots.Of(20), Dots.Of(20)).Element(barcode));

		// Assert
		BarcodeDotsTests.AssertDrawn(BarcodeEncoder.Encode(barcode), expected, expected, image, RasterRotation.None);
	}

	[Fact]
	public void GivenAModuleWidthRoundedUpPastItsSpaceWhenRenderedThenItIsRoundedDown()
	{
		// Arrange — 2.6 dots a module just fits
		BarcodeElement barcode = new BarcodeElement { Kind = BarcodeKind.QrCode, Data = "4711", ModuleWidth = Dots.Of(2.6) };
		double width = 2.6 * (21 + 8);

		// Act
		MonochromeImage image = Dots.Render(page => page.At(Dots.Of(20), Dots.Of(20), Dots.Of(width), Dots.Of(200)).Element(barcode));

		// Assert
		BarcodeDotsTests.AssertDrawn(BarcodeEncoder.Encode(barcode), 2, 2, image, RasterRotation.None);
	}

	[Fact]
	public void GivenASpaceTooNarrowForADotAModuleWhenRenderedThenItThrowsNamingTheBarcode()
	{
		// Act and Assert
		DocumentLayoutException exception = Assert.Throws<DocumentLayoutException>(() => Dots.Render(page => page.At(Dots.Of(20), Dots.Of(20), Dots.Of(60), Dots.Of(40)).Barcode(BarcodeKind.Code128, "ORDER-4711")));
		Assert.Contains("ORDER-4711", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(BarcodeKind.Code128, "ORDER-4711", "ORDER-4711", BarcodeFormat.CODE_128)]
	[InlineData(BarcodeKind.Code39, "CODE39", "CODE39", BarcodeFormat.CODE_39)]
	[InlineData(BarcodeKind.Ean13, "590123412345", "5901234123457", BarcodeFormat.EAN_13)]
	[InlineData(BarcodeKind.Ean8, "9638507", "96385074", BarcodeFormat.EAN_8)]
	[InlineData(BarcodeKind.UpcA, "03600029145", "036000291452", BarcodeFormat.UPC_A)]
	[InlineData(BarcodeKind.Interleaved2Of5, "12345678", "12345678", BarcodeFormat.ITF)]
	[InlineData(BarcodeKind.QrCode, "https://example.com/track/4711", "https://example.com/track/4711", BarcodeFormat.QR_CODE)]
	[InlineData(BarcodeKind.DataMatrix, "Data Matrix 4711", "Data Matrix 4711", BarcodeFormat.DATA_MATRIX)]
	[InlineData(BarcodeKind.Pdf417, "PDF417 4711", "PDF417 4711", BarcodeFormat.PDF_417)]
	public void GivenABarcodeWhenItsDotsAreScannedThenItReadsAsItsData(BarcodeKind kind, string data, string expected, BarcodeFormat format)
	{
		// Arrange — in the middle of the page, where the reader looks for Data Matrix; a linear one with its text
		BarcodeElement barcode = new BarcodeElement { Kind = kind, Data = data, ModuleWidth = Dots.Of(3) };
		BarcodeSymbol symbol = BarcodeEncoder.Encode(barcode);
		double left = (815 - (3 * (symbol.Columns + symbol.QuietZone.Left + symbol.QuietZone.Right))) / 2.0;
		double top = (607 - (symbol.IsLinear ? 120 : 3 * symbol.Rows * symbol.RowHeight)) / 2.0;
		MonochromeImage image = Dots.Render(page => page.At(Dots.Of(left), Dots.Of(top)).Element(barcode));
		byte[] grey = new byte[image.Width * image.Height];

		for (int index = 0; index < grey.Length; index++)
		{
			grey[index] = image.IsBlack(index % image.Width, index / image.Width) ? (byte)0 : (byte)255;
		}

		BarcodeReaderGeneric reader = new BarcodeReaderGeneric
		{
			AutoRotate = false,
			Options = new DecodingOptions { PossibleFormats = [format], TryHarder = true, CharacterSet = "UTF-8" },
		};

		// Act
		Result? result = reader.Decode(new RGBLuminanceSource(grey, image.Width, image.Height, RGBLuminanceSource.BitmapFormat.Gray8));

		// Assert
		Assert.NotNull(result);
		Assert.Equal(expected, result.Text);
	}

	/// <summary>
	/// Checks that a page's black dots are a symbol's dark modules, each as many dots as given, and nothing else.
	/// </summary>
	private static void AssertDrawn(BarcodeSymbol symbol, int module, int barHeight, MonochromeImage image, RasterRotation rotation)
	{
		(int left, int top, int width, int height) = Dots.Ink(image);
		int rowHeight = symbol.IsLinear ? barHeight : symbol.RowHeight * module;
		int symbolWidth = symbol.Columns * module;
		int symbolHeight = symbol.Rows * rowHeight;
		bool isTurned = rotation != RasterRotation.None;

		Assert.Equal(isTurned ? (symbolHeight, symbolWidth) : (symbolWidth, symbolHeight), (width, height));

		int wrong = 0;

		for (int y = 0; y < symbolHeight; y++)
		{
			for (int x = 0; x < symbolWidth; x++)
			{
				(int imageX, int imageY) = rotation switch
				{
					RasterRotation.Clockwise90        => (symbolHeight - 1 - y, x),
					RasterRotation.Counterclockwise90 => (y, symbolWidth - 1 - x),
					_                                 => (x, y),
				};

				wrong += image.IsBlack(left + imageX, top + imageY) == symbol.IsDark(y / rowHeight, x / module) ? 0 : 1;
			}
		}

		Assert.Equal(0, wrong);
	}
}
