using System.Text;
using Latiprimere.Documents.Commands;
using Latiprimere.Documents.Commands.Tests;
using Latiprimere.Documents.Elements;
using Latiprimere.Rendering;
using Xunit;

namespace Latiprimere.Documents.Rendering.Tests;

/// <summary>
/// Documents as ZPL labels (ADR 0090, D4 and D5): each page's graphics read back by a reader written apart from the
/// builder, and compared dot for dot with the page as rendered.
/// </summary>
public sealed class ZplLabelsTests
{
	[Theory]
	[InlineData(203, ZplImageEncoding.Z64)]
	[InlineData(300, ZplImageEncoding.Z64)]
	[InlineData(600, ZplImageEncoding.Z64)]
	[InlineData(203, ZplImageEncoding.Hex)]
	public void GivenADocumentWhenMadeIntoLabelsThenEachPrintsItsPageDotForDot(int dpi, ZplImageEncoding encoding)
	{
		// Arrange
		Document document = ZplLabelsTests.CreateDocument(PageSettings.For(MediaSize.Custom(102, 152)));
		List<MonochromeImage> pages = ZplLabelsTests.Render(document, dpi, RasterRotation.None);

		// Act
		IReadOnlyList<ZplLabel> labels = document.ToZplLabels(new RecordingRasterizer(), new ZplLabelSettings { Dpi = dpi, ImageEncoding = encoding });

		// Assert
		Assert.Equal(2, labels.Count);
		ZplLabelsTests.AssertPrints(pages, labels);
	}

	[Fact]
	public void GivenAPageOverTheBytesAGraphicTakesWhenMadeIntoALabelThenItIsSeveralAndPrintsWhole()
	{
		// Arrange — a frame round the edge, so nothing is cropped: 102 bytes by 1,215 rows
		Document document = Document.Create(PageSettings.For(MediaSize.Custom(102, 152)).WithMargins(Length.Zero), builder => builder.Content(content => content.Absolute(page =>
			page.At(Length.Zero, Length.Zero, Length.FromMillimeters(102), Length.FromMillimeters(152)).Box(null, Color.Black, Dots.Of(4)))));

		// Act
		IReadOnlyList<ZplLabel> labels = document.ToZplLabels(new RecordingRasterizer());

		// Assert
		Assert.Equal(2, ZplGraphics.Read(labels[0].ToArray()).Count);
		ZplLabelsTests.AssertPrints(ZplLabelsTests.Render(document, 203, RasterRotation.None), labels);
	}

	[Fact]
	public void GivenWhiteMarginsWhenMadeIntoALabelThenOnlyWhatIsPrintedIsSent()
	{
		// Arrange — a black box of 40 by 20 dots, 100 dots in, which is 4 past a whole byte, and 50 down
		Document document = Document.Create(PageSettings.For(MediaSize.Custom(102, 76)).WithMargins(Length.Zero), builder => builder.Content(content => content.Absolute(page =>
			page.At(Dots.Of(100), Dots.Of(50), Dots.Of(40), Dots.Of(20)).Background(Color.Black).Spacer(Dots.Of(20)))));

		// Act
		ZplLabel label = Assert.Single(document.ToZplLabels(new RecordingRasterizer()));

		// Assert
		(int x, int y, int bytesPerRow, byte[] rows) = Assert.Single(ZplGraphics.Read(label.ToArray()));
		Assert.Equal((96, 50, 6), (x, y, bytesPerRow));
		Assert.Equal(Enumerable.Repeat<byte[]>([0x0F, 0xFF, 0xFF, 0xFF, 0xFF, 0xF0], 20).SelectMany(row => row), rows);
	}

	[Fact]
	public void GivenALandscapePageWhenMadeIntoLabelsThenItIsTurnedAnticlockwise()
	{
		// Arrange
		Document document = ZplLabelsTests.CreateDocument(PageSettings.For(MediaSize.Custom(102, 152)).Landscape());
		List<MonochromeImage> upright = ZplLabelsTests.Render(document, 203, RasterRotation.None);

		// Act
		IReadOnlyList<ZplLabel> labels = document.ToZplLabels(new RecordingRasterizer());

		// Assert — the page's right is the label's top
		Assert.All(labels, label => Assert.Equal((815, 1215), (label.WidthDots, label.LengthDots)));
		ZplLabelsTests.AssertPrints(ZplLabelsTests.Render(document, 203, RasterRotation.Counterclockwise90), labels);

		MonochromeImage printed = ZplGraphics.Print(labels[0].ToArray(), 815, 1215);
		(int left, int top, int width, int height) = Dots.Ink(upright[0]);
		Assert.Equal((top, 1215 - left - width, height, width), Dots.Ink(printed));
	}

	[Fact]
	public void GivenAPageWiderThanTallButNotLandscapeWhenMadeIntoALabelThenItIsNotTurned()
	{
		// Arrange
		Document document = ZplLabelsTests.CreateDocument(PageSettings.For(MediaSize.Custom(100, 50)));

		// Act
		IReadOnlyList<ZplLabel> labels = document.ToZplLabels(new RecordingRasterizer());

		// Assert
		Assert.All(labels, label => Assert.Equal((799, 400), (label.WidthDots, label.LengthDots)));
		ZplLabelsTests.AssertPrints(ZplLabelsTests.Render(document, 203, RasterRotation.None), labels);
	}

	[Fact]
	public void GivenARollWhenMadeIntoLabelsThenEachIsAsLongAsItsPage()
	{
		// Arrange
		Document document = ZplLabelsTests.CreateDocument(PageSettings.ForRoll(Length.FromMillimeters(102)));
		List<MonochromeImage> pages = ZplLabelsTests.Render(document, 203, RasterRotation.None);

		// Act
		IReadOnlyList<ZplLabel> labels = document.ToZplLabels(new RecordingRasterizer());

		// Assert
		Assert.NotEqual(pages[0].Height, pages[1].Height);
		Assert.All(pages, page => Assert.InRange(page.Height, 100, 1000));
		ZplLabelsTests.AssertPrints(pages, labels);
	}

	[Fact]
	public void GivenABlankPageWhenMadeIntoALabelThenItIsALabelOfItsSizeWithNothingOnIt()
	{
		// Arrange
		Document document = Document.Create(PageSettings.For(MediaSize.Custom(102, 76)), builder => builder.Content(content => content.Text("White", TextStyle.Default.WithColor(Color.White))));

		// Act
		ZplLabel label = Assert.Single(document.ToZplLabels(new RecordingRasterizer()));

		// Assert
		Assert.Equal("^XA\n^CI28\n^PW815\n^LL607\n^XZ\n", Encoding.ASCII.GetString(label.ToArray()));
	}

	[Fact]
	public void GivenOtherSettingsWhenMadeIntoALabelThenItKeepsThem()
	{
		// Arrange
		Document document = ZplLabelsTests.CreateDocument(PageSettings.For(MediaSize.Custom(102, 76)));
		ZplLabelSettings settings = new ZplLabelSettings { HomeX = 8, HomeY = 12, Encoding = ZplEncoding.Windows1252 };

		// Act
		ZplLabel label = document.ToZplLabels(new RecordingRasterizer(), settings)[0];

		// Assert
		Assert.Equal(settings with { WidthDots = 815, LengthDots = 607 }, label.Settings);
	}

	[Theory]
	[InlineData(400, null, null, null)]
	[InlineData(null, 400, null, null)]
	[InlineData(null, null, 50.0, null)]
	[InlineData(null, null, null, 50.0)]
	public void GivenASizeInTheSettingsWhenMadeIntoLabelsThenItIsRefused(int? widthDots, int? lengthDots, double? widthMillimeters, double? lengthMillimeters)
	{
		// Arrange
		Document document = ZplLabelsTests.CreateDocument(PageSettings.For(MediaSize.Custom(102, 76)));
		ZplLabelSettings settings = new ZplLabelSettings { WidthDots = widthDots, LengthDots = lengthDots, WidthMillimeters = widthMillimeters, LengthMillimeters = lengthMillimeters };

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => document.ToZplLabels(new RecordingRasterizer(), settings));

		// Assert
		Assert.Equal("settings", exception.ParamName);
	}

	[Theory]
	[InlineData(0, 76)]
	[InlineData(1201, 76)]
	[InlineData(203, 4100)]
	public void GivenAResolutionOrAPageOutOfRangeWhenMadeIntoLabelsThenItIsRefusedBeforeAnythingIsRendered(int dpi, double height)
	{
		// Arrange — 4,100 mm at 203 dpi is over 32,000 dots
		RecordingRasterizer rasterizer = new RecordingRasterizer();
		Document document = ZplLabelsTests.CreateDocument(PageSettings.For(MediaSize.Custom(40, height)).WithMargins(Length.Zero));

		// Act and Assert
		Assert.Throws<ArgumentOutOfRangeException>(() => document.ToZplLabels(rasterizer, new ZplLabelSettings { Dpi = dpi }));
		Assert.Empty(rasterizer.Bands);
	}

	/// <summary>
	/// Makes a document of two pages.
	/// </summary>
	private static Document CreateDocument(PageSettings page)
	{
		return Document.Create(page, builder => builder.Content(content =>
		{
			content.Text("Anna de Vries", TextStyle.Default.WithSize(13));
			content.HorizontalLine(Length.FromPoints(1));
			content.Barcode(BarcodeKind.Code128, "NWP-0047", Length.FromMillimeters(10));
			content.PageBreak();
			content.QrCode("https://example.com/track/4711", moduleWidth: Length.FromMillimeters(0.5));
		}));
	}

	/// <summary>
	/// Renders a document's pages without making them labels.
	/// </summary>
	private static List<MonochromeImage> Render(Document document, int dpi, RasterRotation rotation)
	{
		return DocumentRasterizer.Render(DocumentRasterizer.LayOut(document, dpi), new RecordingRasterizer(), rotation, DocumentRasterOptions.Default).ToList();
	}

	/// <summary>
	/// Checks that labels print pages dot for dot.
	/// </summary>
	private static void AssertPrints(List<MonochromeImage> pages, IReadOnlyList<ZplLabel> labels)
	{
		Assert.Equal(pages.Count, labels.Count);

		foreach ((MonochromeImage page, ZplLabel label) in pages.Zip(labels))
		{
			Assert.Equal((page.Width, page.Height), (label.WidthDots, label.LengthDots));
			Assert.NotEqual(default, Dots.Ink(page));

			MonochromeImage printed = ZplGraphics.Print(label.ToArray(), page.Width, page.Height);

			for (int y = 0; y < page.Height; y++)
			{
				Assert.True(page.GetRow(y).SequenceEqual(printed.GetRow(y)), $"Row {y} differs.");
			}
		}
	}
}
