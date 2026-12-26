using System.Text;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Tests.Layout;
using Latiprimere.Ipp.Tests.Documents;
using Xunit;

namespace Latiprimere.Documents.Tests;

/// <summary>
/// Images, lines, boxes, ellipses and tables written as PDF and rendered by PDFium (ADR 0078, D12): colours where the
/// layout put them, images turned by their orientation and cut where they cover, dashes with gaps, rounded corners,
/// and an image on every page written into the file once. Pages are 200 by 200 points with no margins, rendered at 2
/// pixels a point.
/// </summary>
public sealed class ShapeRenderingTests
{
	private const double Size = 200; // The page's width and height, in points
	private const int Scale = 2;     // Pixels a point

	[Fact]
	public void GivenAPngWhenRenderedThenItsQuadrantsAreWhereTheLayoutPutThem()
	{
		// Arrange — 160 by 120 points, its quadrants 80 by 60
		DocumentImage image = ShapeLayoutTests.Quadrants();

		// Act
		RenderedPage page = ShapeRenderingTests.Render(content => content.Width(Length.FromPoints(160)).Image(image));

		// Assert
		Assert.Equal((255, 0, 0), page.GetRgb(40 * Scale, 30 * Scale));
		Assert.Equal((0, 255, 0), page.GetRgb(120 * Scale, 30 * Scale));
		Assert.Equal((0, 0, 255), page.GetRgb(40 * Scale, 90 * Scale));
		Assert.Equal((255, 255, 255), page.GetRgb(40 * Scale, 150 * Scale));
	}

	[Fact]
	public void GivenAJpegTurnedAQuarterByItsOrientationWhenRenderedThenItIsShownTheWayUp()
	{
		// Arrange — orientation 6 turns the stored image a quarter clockwise: red, stored top left, is shown top right
		byte[] jpeg = ImageTestData.InsertSegment(ImageTestData.QuadrantsJpeg(), 0xE1, [.. "Exif\0\0"u8, .. ImageTestData.Exif(6)]);
		DocumentImage image = DocumentImage.FromBytes(jpeg);

		// Act — 120 by 160 points as shown
		RenderedPage page = ShapeRenderingTests.Render(content => content.Width(Length.FromPoints(120)).Image(image));

		// Assert
		ShapeRenderingTests.AssertNear((255, 0, 0), page.GetRgb(90 * Scale, 40 * Scale));
		ShapeRenderingTests.AssertNear((0, 0, 255), page.GetRgb(30 * Scale, 40 * Scale));
		ShapeRenderingTests.AssertNear((0, 255, 0), page.GetRgb(90 * Scale, 120 * Scale));
	}

	[Fact]
	public void GivenAnImageThatCoversItsBoxWhenRenderedThenNothingIsDrawnOutsideTheBox()
	{
		// Arrange — 200 by 150 points of image in a box 50 tall, starting 20 down
		DocumentImage image = ShapeLayoutTests.Quadrants();

		// Act
		RenderedPage page = ShapeRenderingTests.Render(content =>
		{
			content.Spacer(Length.FromPoints(20));
			content.Height(Length.FromPoints(50)).Image(image, ImageFit.Cover);
		});

		// Assert — the image's middle band: red and green above its middle, blue below; white outside the box
		Assert.Equal((255, 255, 255), page.GetRgb(50 * Scale, 15 * Scale));
		Assert.Equal((255, 0, 0), page.GetRgb(50 * Scale, 30 * Scale));
		Assert.Equal((0, 0, 255), page.GetRgb(50 * Scale, 60 * Scale));
		Assert.Equal((255, 255, 255), page.GetRgb(50 * Scale, 75 * Scale));
	}

	[Fact]
	public void GivenAnImageOnEveryPageWhenWrittenThenTheFileHoldsItOnce()
	{
		// Arrange
		DocumentImage logo = ShapeLayoutTests.Quadrants();
		Document document = Document.Create(LaidOut.Page(ShapeRenderingTests.Size, ShapeRenderingTests.Size), builder =>
		{
			builder.Header(header => header.Width(Length.FromPoints(40)).Image(logo));
			builder.Content(content => content.Text(LaidOut.NumberedLines(40)));
		});

		// Act
		byte[] pdf = document.ToPdf();

		// Assert
		Assert.True(document.CountPages() >= 3);
		Assert.Equal(1, ShapeRenderingTests.Count(Encoding.Latin1.GetString(pdf), "/Subtype /Image"));

		for (int index = 0; index < document.CountPages(); index++)
		{
			RenderedPage page = RenderedPage.FromPdf(pdf, index, ShapeRenderingTests.Size, ShapeRenderingTests.Size, ShapeRenderingTests.Scale);
			Assert.Equal((255, 0, 0), page.GetRgb(10 * Scale, 7 * Scale));
		}
	}

	[Fact]
	public void GivenABoxWithRoundedCornersWhenRenderedThenItsCornersAreCutAndItsOutlineIsInside()
	{
		// Arrange
		Color fill = Color.FromRgb(255, 0, 0);

		// Act — 200 by 100 points, corners of 30, a black outline 4 thick
		RenderedPage page = ShapeRenderingTests.Render(content => content.Height(Length.FromPoints(100)).Box(fill: fill, stroke: Color.Black, strokeThickness: Length.FromPoints(4), cornerRadius: Length.FromPoints(30)));

		// Assert
		Assert.Equal((255, 255, 255), page.GetRgb(3 * Scale, 3 * Scale));
		Assert.Equal((255, 0, 0), page.GetRgb(100 * Scale, 50 * Scale));
		Assert.True(page.IsDark(100 * Scale, (2 * Scale) - 1));
		Assert.True(page.IsDark(100 * Scale, (98 * Scale) + 1));
		Assert.Equal((255, 255, 255), page.GetRgb(100 * Scale, (100 * Scale) + 2));
	}

	[Fact]
	public void GivenAnEllipseWhenRenderedThenItsMiddleIsFilledAndItsBoxsCornersAreNot()
	{
		// Act
		RenderedPage page = ShapeRenderingTests.Render(content => content.Height(Length.FromPoints(100)).Ellipse(fill: Color.FromRgb(0, 0, 255)));

		// Assert
		Assert.Equal((0, 0, 255), page.GetRgb(100 * Scale, 50 * Scale));
		Assert.Equal((0, 0, 255), page.GetRgb(4 * Scale, 50 * Scale));
		Assert.Equal((255, 255, 255), page.GetRgb(15 * Scale, 10 * Scale));
	}

	[Fact]
	public void GivenADashedLineWhenRenderedThenItHasGapsAndASolidLineHasNone()
	{
		// Act — lines 4 points thick, 10 points apart: dashes of 12 with gaps of 12
		RenderedPage page = ShapeRenderingTests.Render(content =>
		{
			content.HorizontalLine(Length.FromPoints(4), style: LineStyle.Dashed);
			content.Spacer(Length.FromPoints(10));
			content.HorizontalLine(Length.FromPoints(4));
		});

		// Assert
		Assert.True(page.IsDark(6 * Scale, 2 * Scale));
		Assert.False(page.IsDark(18 * Scale, 2 * Scale));
		Assert.True(page.IsDark(30 * Scale, 2 * Scale));
		Assert.All(Enumerable.Range(1, 198), x => Assert.True(page.IsDark(x * Scale, 16 * Scale)));
	}

	[Fact]
	public void GivenATableWithAShadedHeaderWhenRenderedThenTheHeaderIsShadedAndTheRowsAreNot()
	{
		// Arrange
		Color shade = Color.FromGray(200);

		// Act — the header 20 points tall
		RenderedPage page = ShapeRenderingTests.Render(content => content.Table(table =>
		{
			table.Columns(columns => columns.Relative().Fixed(Length.FromPoints(60)));
			table.Header(row =>
			{
				row.Cell().Background(shade).Height(Length.FromPoints(20)).Text("Item");
				row.Cell().Background(shade).Text("Price");
			});
			table.Row("Pen", "1.00");
		}));

		// Assert
		Assert.Equal((200, 200, 200), page.GetRgb(100 * Scale, 18 * Scale));
		Assert.Equal((200, 200, 200), page.GetRgb(190 * Scale, 18 * Scale));
		Assert.Equal((255, 255, 255), page.GetRgb(100 * Scale, 30 * Scale));
	}

	/// <summary>
	/// Renders a one-page document.
	/// </summary>
	private static RenderedPage Render(Action<VerticalStackBuilder> build)
	{
		Document document = Document.Create(LaidOut.Page(ShapeRenderingTests.Size, ShapeRenderingTests.Size), builder => builder.Content(build));

		return RenderedPage.FromPdf(document.ToPdf(), 0, ShapeRenderingTests.Size, ShapeRenderingTests.Size, ShapeRenderingTests.Scale);
	}

	/// <summary>
	/// Checks a JPEG's colour, within what its compression changes.
	/// </summary>
	private static void AssertNear((int R, int G, int B) expected, (int R, int G, int B) actual)
	{
		Assert.True(Math.Abs(expected.R - actual.R) <= 24 && Math.Abs(expected.G - actual.G) <= 24 && Math.Abs(expected.B - actual.B) <= 24, $"Expected about {expected}, got {actual}");
	}

	/// <summary>
	/// Counts a text's occurrences.
	/// </summary>
	private static int Count(string text, string value)
	{
		int count = 0;

		for (int index = text.IndexOf(value, StringComparison.Ordinal); index >= 0; index = text.IndexOf(value, index + 1, StringComparison.Ordinal))
		{
			count++;
		}

		return count;
	}
}
