using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// Adding and taking away a table's columns and rows anywhere in it, spanning cells included, a new table's look, and
/// elements put in its cells (ADR 0081, VD-7h and VD-8 step 4).
/// </summary>
public sealed class TableEditsTests
{
	/// <summary>The table, the content's only element.</summary>
	private static readonly ElementPath Table = ElementPath.Root(DesignPart.Content).Child(0);

	[Theory]
	[InlineData(0, 0, new[] { "", "A", "B" })]
	[InlineData(1, 0, new[] { "A", "", "B" })]
	[InlineData(2, 1, new[] { "A", "B", "" })]
	public void GivenATableWhenAColumnIsInsertedThenEveryRowHasAnEmptyCellThere(int at, int beside, string[] expected)
	{
		// Arrange
		DesignDocument document = TableEditsTests.With([3, 1], TableEditsTests.Row("A", "B"), TableEditsTests.Row("A", "B"));

		// Act
		EditResult result = TableEdits.InsertColumn(document, TableEditsTests.Table, at, beside);

		// Assert
		TableElement table = TableEditsTests.Get(result);
		Assert.All(table.Rows, row => Assert.Equal(expected, TableEditsTests.Texts(row)));
		Assert.Equal(OutlineTarget.TableColumn(TableEditsTests.Table, at), result.Selection);
		result.Document.Validate(DesignPart.Content);
	}

	[Fact]
	public void GivenColumnsOfDifferentWidthsWhenOneIsInsertedOrDeletedThenOnlyItsNeighbourChanges()
	{
		// Arrange
		DesignDocument document = TableEditsTests.With([4, 1, 2], TableEditsTests.Row("A", "B", "C"));

		// Act
		EditResult inserted = TableEdits.InsertColumn(document, TableEditsTests.Table, 1, 0);
		EditResult deleted = TableEdits.DeleteColumn(inserted.Document, TableEditsTests.Table, 1);

		// Assert
		Assert.Equal([2, 2, 1, 2], TableEditsTests.Shares(inserted));
		Assert.Equal([4, 1, 2], TableEditsTests.Shares(deleted));
	}

	[Fact]
	public void GivenEqualColumnsWhenOneIsInsertedOrDeletedThenTheyStayEqual()
	{
		// Arrange
		DesignDocument document = TableEditsTests.With([1, 1], TableEditsTests.Row("A", "B"));

		// Act
		EditResult inserted = TableEdits.InsertColumn(document, TableEditsTests.Table, 1, 0);
		EditResult deleted = TableEdits.DeleteColumn(inserted.Document, TableEditsTests.Table, 0);

		// Assert
		Assert.Equal([1, 1, 1], TableEditsTests.Shares(inserted));
		Assert.Equal([1, 1], TableEditsTests.Shares(deleted));
	}

	[Fact]
	public void GivenACellSpanningColumnsAndRowsWhenOneIsInsertedInsideItThenItSpansThatToo()
	{
		// Arrange: S is over two columns and two rows, with C beside each and D below
		TableRow first = new TableRow { Cells = [TableEditsTests.Cell("S") with { ColumnSpan = 2, RowSpan = 2 }, TableEditsTests.Cell("C")] };
		DesignDocument document = TableEditsTests.With([1, 1, 1], first, TableEditsTests.Row("C"), TableEditsTests.Row("D", "D", "D"));

		// Act
		TableElement wider = TableEditsTests.Get(TableEdits.InsertColumn(document, TableEditsTests.Table, 1, 0));
		TableElement taller = TableEditsTests.Get(TableEdits.InsertRow(document, TableEditsTests.Table, TableSection.Body, 1));

		// Assert
		Assert.Equal(3, wider.Rows[0].Cells[0].ColumnSpan);
		Assert.Equal(["C"], TableEditsTests.Texts(wider.Rows[1]));
		Assert.Equal(["D", "", "D", "D"], TableEditsTests.Texts(wider.Rows[2]));
		Assert.Equal(3, taller.Rows[0].Cells[0].RowSpan);
		Assert.Equal([""], TableEditsTests.Texts(taller.Rows[1]));
		Assert.Equal(4, taller.Rows.Count);
	}

	[Fact]
	public void GivenACellSpanningRowsWhenItsFirstRowIsDeletedThenItGoesOnInTheNextInItsColumn()
	{
		// Arrange: S is in the second column, over both rows
		TableRow first = new TableRow { Cells = [TableEditsTests.Cell("A"), TableEditsTests.Cell("S") with { RowSpan = 2 }, TableEditsTests.Cell("C")] };
		DesignDocument document = TableEditsTests.With([1, 1, 1], first, TableEditsTests.Row("D", "F"));

		// Act
		EditResult result = TableEdits.DeleteRow(document, TableEditsTests.Table, TableSection.Body, 0);
		EditResult second = TableEdits.DeleteRow(document, TableEditsTests.Table, TableSection.Body, 1);

		// Assert
		TableRow left = Assert.Single(TableEditsTests.Get(result).Rows);
		Assert.Equal(["D", "S", "F"], TableEditsTests.Texts(left));
		Assert.Equal(1, left.Cells[1].RowSpan);
		Assert.Equal(1, Assert.Single(TableEditsTests.Get(second).Rows).Cells[1].RowSpan);
		result.Document.Validate(DesignPart.Content);
	}

	[Fact]
	public void GivenATableWhenItsCountsAreTypedThenTheLastColumnsAndRowsComeAndGo()
	{
		// Arrange
		DesignDocument document = TableEditsTests.With([1, 1], TableEditsTests.Row("A", "B"));
		DesignProperty[] properties = ElementProperties.For(document, TableEditsTests.Table).ToArray();
		TextDesignProperty columns = properties.OfType<TextDesignProperty>().Single(property => property.Name == DesignerStrings.PropertyColumns);
		TextDesignProperty rows = properties.OfType<TextDesignProperty>().Single(property => property.Name == DesignerStrings.PropertyRows);

		// Act
		DesignDocument grown = rows.Write(columns.Write(document, "4"), "3");
		DesignDocument shrunk = rows.Write(columns.Write(grown, "1"), "1");

		// Assert
		TableElement large = (TableElement)grown.Get(TableEditsTests.Table);
		Assert.Equal((4, 3), (large.Columns.Count, large.Rows.Count));
		Assert.All(large.Rows, row => Assert.Equal(4, row.Cells.Count));
		Assert.Equal(["A"], TableEditsTests.Texts(Assert.Single(((TableElement)shrunk.Get(TableEditsTests.Table)).Rows)));
		Assert.Equal("4", columns.Read(grown));
	}

	[Fact]
	public void GivenADocumentWithItsOwnTextStyleWhenATableIsMadeThenItsHeaderIsThatInBoldWithLines()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers() with { DefaultTextStyle = TextStyle.Default.WithSize(8) };

		// Act
		TableElement table = (TableElement)NewElements.Make(NewElementKind.Table, document);

		// Assert
		Assert.Equal(TextStyle.Default.WithSize(8) with { IsBold = true }, table.HeaderStyle);
		Assert.Equal(new TableLines { Outer = true, UnderHeader = true }, table.Lines);
	}

	[Fact]
	public void GivenABoldHeaderWhenItsTextsStyleIsReadThenItIsBoldAndCanBeMadeOtherwiseAlone()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers() with { Content = PanelElement.Stacked([NewElements.Make(NewElementKind.Table)]) };
		ElementPath heading = TableEditsTests.Table.Child(0);
		BooleanDesignProperty bold = ElementProperties.For(document, heading).OfType<BooleanDesignProperty>().Single(property => property.Name == DesignerStrings.PropertyBold);

		// Act
		DesignDocument changed = bold.Write(document, false);

		// Assert
		Assert.True(bold.Read(document));
		Assert.False(bold.Read(changed));
		Assert.True(changed.StyleAround(TableEditsTests.Table.Child(1)).IsBold);
	}

	[Fact]
	public void GivenATablesColumnWhenItsAlignmentIsSetThenItsEdgesOnThePageStayWhereTheyWere()
	{
		// Arrange
		DesignDocument document = TableEditsTests.With([3, 1], TableEditsTests.Row("A", "B"));
		ChoiceDesignProperty alignment = ElementProperties.ForColumn(document, TableEditsTests.Table, 1, null).OfType<ChoiceDesignProperty>().Single(property => property.Name == DesignerStrings.PropertyAlignment);

		// Act
		DesignDocument right = alignment.Write(document, (int)HorizontalAlignment.Right);

		// Assert
		Assert.Equal(HorizontalAlignment.Right, ((TableElement)right.Get(TableEditsTests.Table)).Columns[1].Alignment);
		Assert.Equal(TableEditsTests.Edges(document), TableEditsTests.Edges(right));
	}

	[Fact]
	public void GivenACellWhenAnElementIsPutInItThenItReplacesEmptyTextOrGoesBelow()
	{
		// Arrange
		DesignDocument document = TableEditsTests.With([1, 1], TableEditsTests.Row("", "B"));
		LineElement line = new LineElement();

		// Act
		EditResult empty = EditCommands.InsertInto(document, TableEditsTests.Table, 0, line);
		EditResult below = EditCommands.InsertInto(document, TableEditsTests.Table, 1, line);
		EditResult third = EditCommands.InsertInto(below.Document, TableEditsTests.Table, 1, new SpacerElement());

		// Assert
		Assert.IsType<LineElement>(empty.Document.Get(TableEditsTests.Table.Child(0)));
		Assert.Equal(OutlineTarget.Element(TableEditsTests.Table.Child(0)), empty.Selection);
		Assert.Equal([typeof(TextElement), typeof(LineElement)], TableEditsTests.Kinds(below, 1));
		Assert.Equal([typeof(TextElement), typeof(LineElement), typeof(SpacerElement)], TableEditsTests.Kinds(third, 1));
	}

	[Fact]
	public void GivenACellsTextWhenItIsMovedToAnEmptyCellThenItsOwnIsLeftEmpty()
	{
		// Arrange
		DesignDocument document = TableEditsTests.With([1, 1], TableEditsTests.Row("", "B"));

		// Act
		EditResult moved = EditCommands.Move(document, TableEditsTests.Table.Child(1), TableEditsTests.Table, 0);
		EditResult copied = EditCommands.CopyTo(document, TableEditsTests.Table.Child(1), TableEditsTests.Table, 0);
		EditResult same = EditCommands.Move(document, TableEditsTests.Table.Child(1), TableEditsTests.Table, 1);

		// Assert
		Assert.Equal(["B", ""], TableEditsTests.Texts(TableEditsTests.Get(moved).Rows[0]));
		Assert.Equal(["B", "B"], TableEditsTests.Texts(TableEditsTests.Get(copied).Rows[0]));
		Assert.Equal(OutlineTarget.Element(TableEditsTests.Table.Child(0)), moved.Selection);
		Assert.Same(document, same.Document);
	}

	/// <summary>Gets the kinds of element stacked in a cell.</summary>
	/// <param name="result">The document.</param>
	/// <param name="cell">The cell.</param>
	/// <returns>Their types.</returns>
	private static IEnumerable<Type> Kinds(EditResult result, int cell)
	{
		return ElementTree.Children(result.Document.Get(TableEditsTests.Table.Child(cell))).Select(child => child.GetType());
	}

	/// <summary>Gets where the table's columns are on the page.</summary>
	/// <param name="document">The document.</param>
	/// <returns>Each column's left and width, to a hundredth of a point.</returns>
	private static IEnumerable<(double, double)> Edges(DesignDocument document)
	{
		CanvasPage page = CanvasLayout.LayOut(document).Pages[0];

		return TableColumns.On((TableElement)document.Get(TableEditsTests.Table), TableEditsTests.Table, page.Cells)!
			.Select(column => (Math.Round(column.Left, 2), Math.Round(column.Width, 2)));
	}

	/// <summary>Gets the table of a result.</summary>
	/// <param name="result">The result.</param>
	/// <returns>The table.</returns>
	private static TableElement Get(EditResult result)
	{
		return (TableElement)result.Document.Get(TableEditsTests.Table);
	}

	/// <summary>Gets the columns' shares.</summary>
	/// <param name="result">The result.</param>
	/// <returns>The shares.</returns>
	private static IEnumerable<double> Shares(EditResult result)
	{
		return TableEditsTests.Get(result).Columns.Select(column => column.Width.Share);
	}

	/// <summary>Gets a row's texts.</summary>
	/// <param name="row">The row.</param>
	/// <returns>Each cell's text.</returns>
	private static IEnumerable<string> Texts(TableRow row)
	{
		return row.Cells.Select(cell => string.Concat(((TextElement)cell.Content).Runs.OfType<PlainTextRun>().Select(run => run.Text)));
	}

	/// <summary>Makes a cell of text.</summary>
	/// <param name="text">The text.</param>
	/// <returns>The cell.</returns>
	private static TableCell Cell(string text)
	{
		return new TableCell { Content = NewElements.Text(text) };
	}

	/// <summary>Makes a row of texts.</summary>
	/// <param name="texts">The texts.</param>
	/// <returns>The row.</returns>
	private static TableRow Row(params string[] texts)
	{
		return new TableRow { Cells = texts.Select(TableEditsTests.Cell).ToList() };
	}

	/// <summary>Makes a document of one table.</summary>
	/// <param name="shares">The columns' shares.</param>
	/// <param name="rows">The body's rows.</param>
	/// <returns>The document.</returns>
	private static DesignDocument With(double[] shares, params TableRow[] rows)
	{
		return SampleDocuments.Containers() with
		{
			Content = PanelElement.Stacked([new TableElement { Columns = shares.Select(share => TableColumn.Relative(share)).ToList(), Rows = rows }]),
		};
	}
}
