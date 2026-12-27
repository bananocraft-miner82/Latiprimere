using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// Edits of several elements at once (ADR 0081 as amended on 2026-12-26).
/// </summary>
public sealed class ManyElementsTests
{
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	[Fact]
	public void GivenAnElementAndOneInsideItWhenMadeIndependentThenOnlyTheOuterIsLeftInTheDocumentsOrder()
	{
		// Act
		IReadOnlyList<ElementPath> left = ManyElements.Independent(
		[
			ElementPath.Root(DesignPart.Footer), ManyElementsTests.At(2), ManyElementsTests.At(1, 0), ManyElementsTests.At(0), ManyElementsTests.At(1), ManyElementsTests.At(2),
			ElementPath.Root(DesignPart.Header),
		]);

		// Assert
		Assert.Equal([ElementPath.Root(DesignPart.Header), ManyElementsTests.At(0), ManyElementsTests.At(1), ManyElementsTests.At(2), ElementPath.Root(DesignPart.Footer)], left);
	}

	[Fact]
	public void GivenSeveralWhenDeletedThenEachGoesAndWhatTookTheFirstsPlaceIsChosen()
	{
		// Act
		EditResult result = ManyElements.Delete(ManyElementsTests.Texts("A", "B", "C", "D"), [ManyElementsTests.At(1), ManyElementsTests.At(2)]);

		// Assert
		Assert.Equal("AD", ManyElementsTests.Read(result.Document));
		Assert.Equal(OutlineTarget.Element(ManyElementsTests.At(1)), result.Selection);
	}

	[Fact]
	public void GivenSeveralInDifferentPanelsWhenDuplicatedThenEachPanelsCopiesFollowItsLastInOrder()
	{
		// Arrange: a row with two texts between A and B
		DesignDocument document = ManyElementsTests.Of(ManyElementsTests.Text("A"), ManyElementsTests.Row("x", "y"), ManyElementsTests.Text("B"));

		// Act
		EditResult result = ManyElements.Duplicate(document, [ManyElementsTests.At(0), ManyElementsTests.At(1, 0), ManyElementsTests.At(2)], Length.Zero);

		// Assert: the copies are chosen, the last one last
		Assert.Equal("A[xxy]BAB", ManyElementsTests.Read(result.Document));
		Assert.Equal(OutlineTarget.Element(ManyElementsTests.At(1, 1)), result.Selection);
		Assert.Equal([ManyElementsTests.At(3), ManyElementsTests.At(4)], result.Others);
	}

	[Theory]
	[InlineData(false, "BCAD")]
	[InlineData(true, "ADBC")]
	public void GivenTwoNextToEachOtherWhenMovedThenTheyMoveTogether(bool down, string expected)
	{
		// Act
		EditResult result = ManyElements.MoveBy(ManyElementsTests.Texts("A", "B", "C", "D"), [ManyElementsTests.At(1), ManyElementsTests.At(2)], ManyElementsTests.At(1), down);

		// Assert: the one chosen last still is
		Assert.Equal(expected, ManyElementsTests.Read(result.Document));
		Assert.Equal("B", ManyElementsTests.Read(result.Document.Get(result.Selection.Path!)));
		Assert.Equal("C", ManyElementsTests.Read(result.Document.Get(Assert.Single(result.Others))));
	}

	[Fact]
	public void GivenSomeAtTheTopWhenMovedUpThenTheOthersCloseUpAndThenNothingChanges()
	{
		// Arrange
		DesignDocument document = ManyElementsTests.Texts("A", "B", "C");

		// Act
		EditResult once = ManyElements.MoveBy(document, [ManyElementsTests.At(0), ManyElementsTests.At(2)], ManyElementsTests.At(2), down: false);
		EditResult twice = ManyElements.MoveBy(once.Document, [ManyElementsTests.At(0), ManyElementsTests.At(1)], ManyElementsTests.At(1), down: false);

		// Assert: not a step to undo
		Assert.Equal("ACB", ManyElementsTests.Read(once.Document));
		Assert.Same(once.Document, twice.Document);
	}

	[Theory]
	[InlineData(0, false, "BDAC")]
	[InlineData(2, false, "ABDC")]
	[InlineData(4, false, "ACBD")]
	[InlineData(0, true, "BDABCD")]
	public void GivenSeveralWhenMovedOrCopiedToAPlaceThenTheyAreThereTogetherInOrder(int index, bool copy, string expected)
	{
		// Act
		EditResult result = ManyElements.MoveTo(ManyElementsTests.Texts("A", "B", "C", "D"), [ManyElementsTests.At(1), ManyElementsTests.At(3)], ManyElementsTests.At(3), ManyElementsTests.Content, index, copy);

		// Assert
		Assert.Equal(expected, ManyElementsTests.Read(result.Document));
		Assert.Equal("D", ManyElementsTests.Read(result.Document.Get(result.Selection.Path!)));
		Assert.Equal("B", ManyElementsTests.Read(result.Document.Get(Assert.Single(result.Others))));
	}

	[Fact]
	public void GivenAPanelAndATextWhenMovedToAnEmptyCellThenTheyAreStackedAndTheTextIsNotPutInThePanel()
	{
		// Arrange
		TableElement table = new TableElement { Columns = [TableColumn.Relative(1)], Rows = [new TableRow { Cells = [new TableCell { Content = ManyElementsTests.Text(string.Empty) }] }] };
		DesignDocument document = ManyElementsTests.Of(PanelElement.Stacked([ManyElementsTests.Text("x")]), ManyElementsTests.Text("A"), table);

		// Act
		EditResult result = ManyElements.MoveTo(document, [ManyElementsTests.At(0), ManyElementsTests.At(1)], ManyElementsTests.At(1), ManyElementsTests.At(2), 0, copy: false);

		// Assert
		Assert.Equal("[[[x]A]]", ManyElementsTests.Read(result.Document));
	}

	[Fact]
	public void GivenAPlaceInsideOneOfThemWhenMovedOrCopiedThereThenItIsRefused()
	{
		// Arrange
		DesignDocument document = ManyElementsTests.Of(ManyElementsTests.Text("A"), ManyElementsTests.Row("x", "y"));

		// Act and assert
		Assert.Throws<InvalidOperationException>(() => ManyElements.MoveTo(document, [ManyElementsTests.At(0), ManyElementsTests.At(1)], ManyElementsTests.At(1), ManyElementsTests.At(1), 0, copy: false));
		Assert.Throws<InvalidOperationException>(() => ManyElements.MoveTo(document, [ManyElementsTests.At(0), ManyElementsTests.At(1)], ManyElementsTests.At(1), ManyElementsTests.At(1), 0, copy: true));
	}

	[Fact]
	public void GivenOneObjectUsedTwiceInADocumentWhenBothAreMovedThenBothMove()
	{
		// Arrange: a document made in code can hold one object in two places
		TextElement shared = ManyElementsTests.Text("S");
		DesignDocument document = ManyElementsTests.Of(shared, ManyElementsTests.Text("A"), shared, ManyElementsTests.Text("B"));

		// Act
		EditResult result = ManyElements.MoveTo(document, [ManyElementsTests.At(0), ManyElementsTests.At(2)], ManyElementsTests.At(2), ManyElementsTests.Content, 4, copy: false);

		// Assert
		Assert.Equal("ABSS", ManyElementsTests.Read(result.Document));
		Assert.Equal(OutlineTarget.Element(ManyElementsTests.At(3)), result.Selection);
		Assert.Equal([ManyElementsTests.At(2)], result.Others);
	}

	[Fact]
	public void GivenPlacedItemsWhenMovedPastTheEdgeThenTheyStopTogetherAndKeepTheirDistance()
	{
		// Act: 20 mm left, though the first is only 5 mm from the edge
		EditResult result = ManyElements.Place(ManyElementsTests.Placed((5, 10), (25, 30)), [ManyElementsTests.At(0), ManyElementsTests.At(1)], ManyElementsTests.At(1), -20, 3);

		// Assert
		Assert.Equal([(0, 13), (20, 33)], ManyElementsTests.Places(result.Document));
	}

	[Fact]
	public void GivenPlacedItemsWhenDuplicatedThenTheCopiesKeepTheirSizesAndAreMovedALittle()
	{
		// Act
		EditResult result = ManyElements.Duplicate(ManyElementsTests.Placed((5, 10), (25, 30)), [ManyElementsTests.At(0), ManyElementsTests.At(1)], Length.FromMillimeters(5));

		// Assert
		Assert.Equal([(5, 10), (25, 30), (10, 15), (30, 35)], ManyElementsTests.Places(result.Document));
		Assert.All(((PanelElement)result.Document.Content).Items, item => Assert.Equal(12, item.Width!.Value.FixedWidth.Millimeters, 3));
	}

	[Fact]
	public void GivenPlacedItemsWhenPastedTwiceThenEachTimeTheyAreMovedOnAndKeepTheirDistance()
	{
		// Arrange
		DesignDocument document = ManyElementsTests.Placed((5, 10), (25, 30));
		IReadOnlyList<KeptElement> kept = ManyElements.Keep(document, [ManyElementsTests.At(0), ManyElementsTests.At(1)]);

		// Act
		EditResult once = ManyElements.Paste(document, OutlineTarget.Element(ManyElementsTests.At(1)), beside: true, kept, Length.FromMillimeters(5));
		EditResult twice = ManyElements.Paste(once.Document, once.Selection, beside: true, kept, Length.FromMillimeters(5));

		// Assert
		Assert.Equal([(5, 10), (25, 30), (10, 15), (30, 35), (15, 20), (35, 40)], ManyElementsTests.Places(twice.Document));
	}

	[Fact]
	public void GivenPlacedItemsCutWhenPastedBackThenTheyAreWhereTheyWere()
	{
		// Arrange
		DesignDocument document = ManyElementsTests.Placed((5, 10), (25, 30), (50, 50));
		IReadOnlyList<ElementPath> two = [ManyElementsTests.At(0), ManyElementsTests.At(1)];
		IReadOnlyList<KeptElement> kept = ManyElements.Keep(document, two);
		DesignDocument cut = ManyElements.Delete(document, two).Document;

		// Act
		EditResult result = ManyElements.Paste(cut, OutlineTarget.Element(ManyElementsTests.Content), beside: false, kept, Length.FromMillimeters(5));

		// Assert
		Assert.Equal([(50, 50), (5, 10), (25, 30)], ManyElementsTests.Places(result.Document));
	}

	private static ElementPath At(params int[] indexes)
	{
		return new ElementPath(DesignPart.Content, [.. indexes]);
	}

	private static TextElement Text(string text)
	{
		return SampleDocuments.Text(text);
	}

	private static PanelElement Row(params string[] texts)
	{
		return new PanelElement { Mode = PanelMode.StackHorizontally, Items = texts.Select(text => new PanelItem { Content = ManyElementsTests.Text(text) }).ToList() };
	}

	private static DesignDocument Of(params DocumentElement[] elements)
	{
		return new DesignDocument { Page = PageSettings.For(MediaSize.A4), Content = PanelElement.Stacked(elements) };
	}

	private static DesignDocument Texts(params string[] texts)
	{
		return ManyElementsTests.Of(texts.Select(ManyElementsTests.Text).ToArray());
	}

	private static DesignDocument Placed(params (double X, double Y)[] places)
	{
		return ManyElementsTests.Of() with
		{
			Content = new PanelElement
			{
				Mode = PanelMode.Absolute,
				Items = places.Select(place => new PanelItem
				{
					X       = Length.FromMillimeters(place.X),
					Y       = Length.FromMillimeters(place.Y),
					Width   = ItemWidth.Fixed(Length.FromMillimeters(12)),
					Content = ManyElementsTests.Text("T")
				}).ToList(),
			},
		};
	}

	private static IEnumerable<(double X, double Y)> Places(DesignDocument document)
	{
		return ((PanelElement)document.Content).Items.Select(item => (Math.Round(item.X!.Value.Millimeters, 3), Math.Round(item.Y!.Value.Millimeters, 3)));
	}

	private static string Read(DesignDocument document)
	{
		return string.Concat(ElementTree.Children(document.Content).Select(ManyElementsTests.Read));
	}

	private static string Read(DocumentElement element)
	{
		return element is TextElement text ? string.Concat(text.Runs.OfType<PlainTextRun>().Select(run => run.Text)) : $"[{string.Concat(ElementTree.Children(element).Select(ManyElementsTests.Read))}]";
	}
}
