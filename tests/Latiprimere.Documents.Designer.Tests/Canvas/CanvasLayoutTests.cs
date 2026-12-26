using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Layout;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Canvas;

/// <summary>
/// A design laid out for the canvas (ADR 0081, D6): by the printout's own layout, with where each element landed,
/// recorded only for the designer.
/// </summary>
public sealed class CanvasLayoutTests
{
	[Fact]
	public void GivenADesignWhenLaidOutThenEachElementHasABoxWhereItLanded()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers();
		double left = design.Page.Margins.Left.Points;
		double top = design.Page.Margins.Top.Points;

		// Act
		CanvasLayout layout = CanvasLayout.LayOut(design);

		// Assert
		CanvasPage page = Assert.Single(layout.Pages);
		Assert.Equal(design.Page.Width.Points, page.Width, 6);
		ElementBox header = page.Boxes.Single(box => box.Path.Equals(ElementPath.Root(DesignPart.Header)));
		Assert.Equal(left, header.X, 6);
		Assert.Equal(top, header.Y, 6);
		ElementBox placed = page.Boxes.Single(box => box.Path.Equals(new ElementPath(DesignPart.Content, [2, 0])));
		ElementBox absolute = page.Boxes.Single(box => box.Path.Equals(new ElementPath(DesignPart.Content, [2])));
		Assert.Equal(absolute.X + Length.FromMillimeters(5).Points, placed.X, 6);
		Assert.Equal(absolute.Y + Length.FromMillimeters(10).Points, placed.Y, 6);
		Assert.Equal(Length.FromMillimeters(20).Points, placed.Width, 6);
		Assert.Equal(14, page.Boxes.Select(box => box.Path).Distinct().Count());
		Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(layout.Pdf, 0, 5), StringComparison.Ordinal);
	}

	[Fact]
	public void GivenContentOverSeveralPagesWhenLaidOutThenItHasABoxOnEachAndTheFooterIsAtTheBottom()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers() with
		{
			Content = PanelElement.Stacked(Enumerable.Range(1, 120).Select(number => (DocumentElement)SampleDocuments.Text("Line " + number)).ToList()),
			Footer = SampleDocuments.Text("Footer"),
		};

		// Act
		CanvasLayout layout = CanvasLayout.LayOut(design);

		// Assert
		Assert.True(layout.Pages.Count >= 2);
		Assert.All(layout.Pages, page => Assert.Contains(page.Boxes, box => box.Path.Equals(ElementPath.Root(DesignPart.Content))));
		ElementBox footer = layout.Pages[0].Boxes.Single(box => box.Path.Equals(ElementPath.Root(DesignPart.Footer)));
		Assert.Equal(design.Page.Height.Points - design.Page.Margins.Bottom.Points, footer.Y + footer.Height, 6);
	}

	[Fact]
	public void GivenARollWhenLaidOutThenItsPageIsAsLongAsPrinted()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers() with { Page = PageSettings.ForRoll(Length.FromMillimeters(80)), Footer = SampleDocuments.Text("Footer") };

		// Act
		CanvasPage page = Assert.Single(CanvasLayout.LayOut(design).Pages);

		// Assert
		ElementBox footer = page.Boxes.Single(box => box.Path.Equals(ElementPath.Root(DesignPart.Footer)));
		Assert.Equal(DesignView.Build(design).Document.GetPaper().HeightMillimeters, Length.FromPoints(page.Height).Millimeters, 2);
		Assert.Equal(page.Height - design.Page.Margins.Bottom.Points, footer.Y + footer.Height, 0.05);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void GivenAnEmptyRollWhenLaidOutThenThereIsRoomToDropInto(bool hasFooter)
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers() with
		{
			Page = PageSettings.ForRoll(Length.FromMillimeters(80)),
			Content = PanelElement.Stacked([]),
			Header = null,
			Footer = hasFooter ? SampleDocuments.Text("Footer") : null,
		};

		// Act
		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;
		CanvasDropTarget? target = DropFinder.FindNew(design, pages, 0, Length.FromMillimeters(40).Points, Length.FromMillimeters(25).Points, 4);

		// Assert
		Assert.Equal(ElementPath.Root(DesignPart.Content), target?.Into);
		Assert.True(DesignView.Build(design).Document.GetPaper().HeightMillimeters < 20);
	}

	[Fact]
	public void GivenADocumentWhenLaidOutForPrintingThenNoElementIsMarked()
	{
		// Arrange
		(Document document, _) = DesignView.Build(SampleDocuments.Containers());

		// Act
		IReadOnlyList<PageLayout> printed = DocumentPaginator.Paginate(document);
		IReadOnlyList<PageLayout> designed = DocumentPaginator.Paginate(document, marksElements: true);

		// Assert
		Assert.DoesNotContain(printed.SelectMany(page => page.Commands), command => command is ElementMark or CellMark);
		Assert.Equal(printed[0].Commands.Select(command => command.GetType()), designed[0].Commands.Where(command => command is not (ElementMark or CellMark)).Select(command => command.GetType()));
	}

	[Fact]
	public void GivenADesignThatCantBeLaidOutWhenLaidOutThenWhyIsThrown()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers() with
		{
			Content = new SizeElement { Width = Length.FromMillimeters(10), Content = new BarcodeElement { Kind = BarcodeKind.Code128, Data = "123456", ModuleWidth = Length.FromMillimeters(1) } },
		};

		// Act
		void act()
		{
			_ = CanvasLayout.LayOut(design);
		}

		// Assert
		Assert.Throws<DocumentLayoutException>(act);
	}
}
