using Latiprimere.Documents.Layout;
using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;
using Xunit;

namespace Latiprimere.Documents.Tests.Layout;

/// <summary>
/// Pages of a roll (ADR 0090, D6): each as long as its header, content, footer and margins, and content past the longest
/// page on another. Text is Helvetica at 10 points, 12 points a line.
/// </summary>
public sealed class RollLayoutTests
{
	/// <summary>The most a page rounds up by, in points: a hundredth of a millimetre.</summary>
	private const double Rounding = 0.03;

	[Fact]
	public void GivenARollWhenLaidOutThenThePageEndsUnderItsFooter()
	{
		// Arrange — margins of 10 above, 20 below
		Document document = RollLayoutTests.Create(builder =>
		{
			builder.Header(header => header.Text(LaidOut.NumberedLines(2, "H")));
			builder.Content(content => content.Text(LaidOut.NumberedLines(5)));
			builder.Footer(footer => footer.Text(LaidOut.NumberedLines(1, "F")));
		});

		// Act
		PageLayout page = Assert.Single(document.Pages);

		// Assert — eight lines
		Assert.InRange(page.Height, 10 + 96 + 20, 10 + 96 + 20 + RollLayoutTests.Rounding);
		Dictionary<string, double> tops = LaidOut.Lines(page).ToDictionary(line => line.Text, line => line.Top);
		Assert.Equal(10, tops["H1"], 6);
		Assert.Equal(34, tops["L1"], 6);
		Assert.Equal(94, tops["F1"], 6);
	}

	[Fact]
	public void GivenAFixedPageWhenLaidOutThenItIsItsPagesHeight()
	{
		// Arrange
		Document document = Document.Create(PageSettings.For(MediaSize.A6), builder => builder.Content(content => content.Text("A")));

		// Act and Assert
		Assert.Equal(document.Page.Height.Points, Assert.Single(document.Pages).Height);
	}

	[Fact]
	public void GivenAnEmptyRollWithNoMarginsWhenLaidOutThenThePageIsTheShortestPdfHas()
	{
		// Arrange
		Document document = Document.Create(PageSettings.ForRoll(Length.FromMillimeters(80)).WithMargins(Length.Zero), builder => builder.Content(content => content.Spacer(Length.Zero)));

		// Act and Assert
		Assert.InRange(Assert.Single(document.Pages).Height, 3, 3 + RollLayoutTests.Rounding);
	}

	[Fact]
	public void GivenAPageBreakOnARollWhenLaidOutThenEachPageIsAsLongAsItsOwnContent()
	{
		// Arrange
		Document document = RollLayoutTests.Create(builder => builder.Content(content =>
		{
			content.Text(LaidOut.NumberedLines(3));
			content.PageBreak();
			content.Text(LaidOut.NumberedLines(7, "M"));
		}));

		// Act
		IReadOnlyList<PageLayout> pages = document.Pages;

		// Assert
		Assert.Equal(2, pages.Count);
		Assert.InRange(pages[0].Height, 30 + 36, 30 + 36 + RollLayoutTests.Rounding);
		Assert.InRange(pages[1].Height, 30 + 84, 30 + 84 + RollLayoutTests.Rounding);
	}

	[Fact]
	public void GivenMoreThanTheLongestPageWhenLaidOutThenItGoesOnOnAnotherNoneLongerAndNothingLost()
	{
		// Arrange — 14,400 points, less 30 of margins and a line of header, is 1,196 lines
		Document document = RollLayoutTests.Create(builder =>
		{
			builder.Header(header => header.Text("Head"));
			builder.Content(content => content.Text(LaidOut.NumberedLines(1500)));
		});

		// Act
		IReadOnlyList<PageLayout> pages = document.Pages;

		// Assert
		Assert.Equal(2, pages.Count);
		Assert.All(pages, page => Assert.InRange(page.Height, 0, 14_400 + RollLayoutTests.Rounding));
		Assert.Equal(1 + 1196, LaidOut.Texts(pages[0]).Length);
		Assert.Equal(Enumerable.Range(1, 1500).Select(number => "L" + number), pages.SelectMany(page => LaidOut.Texts(page).Skip(1)));
		Assert.InRange(pages[1].Height, 30 + (305 * 12), 30 + (305 * 12) + RollLayoutTests.Rounding);
	}

	[Fact]
	public void GivenContentStretchedOnAPageWhenLaidOutOnARollThenItTakesOnlyItsOwnHeight()
	{
		// Arrange — aligned to the bottom, and flowing down columns
		Document document = RollLayoutTests.Create(builder => builder.Content(content =>
		{
			content.AlignBottom().Text("Bottom");
			content.FlowVertically(flow =>
			{
				flow.Item().Text("One");
				flow.Item().Text("Two");
			});
		}));

		// Act
		PageLayout page = Assert.Single(document.Pages);

		// Assert
		Assert.InRange(page.Height, 30 + 36, 30 + 36 + RollLayoutTests.Rounding);
		Assert.Equal([10.0, 22.0, 34.0], LaidOut.Lines(page).Select(line => Math.Round(line.Top, 6)));
	}

	[Fact]
	public void GivenTheTotalOfPagesOnARollWhenLaidOutThenItIsRight()
	{
		// Arrange
		Document document = RollLayoutTests.Create(builder =>
		{
			builder.Content(content =>
			{
				content.Text("A");
				content.PageBreak();
				content.Text("B");
			});
			builder.Footer(footer => footer.PageNumber("{0} of {1}"));
		});

		// Act and Assert
		Assert.Equal(["1 of 2", "2 of 2"], document.Pages.Select(page => LaidOut.Texts(page).Single(text => text.Contains("of", StringComparison.Ordinal))));
	}

	[Fact]
	public void GivenARollWhenWrittenAsPdfThenEachPageIsAsLongAsItsContent()
	{
		// Arrange
		Document document = RollLayoutTests.Create(builder => builder.Content(content =>
		{
			content.Text(LaidOut.NumberedLines(3));
			content.PageBreak();
			content.Text(LaidOut.NumberedLines(7, "M"));
		}));

		// Act
		using IRasterDocument pdf = new PdfiumRasterizer().Open(new MemoryStream(document.ToPdf()));

		// Assert
		Assert.Equal(2, pdf.PageCount);

		for (int index = 0; index < 2; index++)
		{
			Assert.Equal(document.Page.Width.Points, pdf.GetPageSize(index).WidthPoints, 0.01);
			Assert.Equal(document.Pages[index].Height, pdf.GetPageSize(index).HeightPoints, 0.01);
		}
	}

	/// <summary>
	/// Makes a document on a roll 80 mm wide, with margins of 10 points above and 20 below.
	/// </summary>
	private static Document Create(Action<DocumentBuilder> build)
	{
		PageSettings page = PageSettings.ForRoll(Length.FromMillimeters(80)).WithMargins(new Edges(Length.FromPoints(10), Length.FromPoints(10), Length.FromPoints(10), Length.FromPoints(20)));

		return Document.Create(page, build);
	}
}
