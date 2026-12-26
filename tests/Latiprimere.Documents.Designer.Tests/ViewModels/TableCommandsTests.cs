using System.Text;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.Tests.Models;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.ViewModels;

/// <summary>
/// The table's commands from anywhere in it, its columns and cells chosen, and a list dropped on the pages (ADR 0081,
/// VD-7h and VD-8 step 4). The sample's table has a header row, cells 0 and 1, and a body row, cells 2 and 3.
/// </summary>
public sealed class TableCommandsTests
{
	/// <summary>The sample's table.</summary>
	private static readonly ElementPath Table = ElementPath.Root(DesignPart.Content).Child(3);

	[Fact]
	public void GivenACellsTextChosenWhenColumnsAndRowsAreInsertedThenTheyGoBesideIt()
	{
		// Act
		TableElement left = TableCommandsTests.After(designer => designer.InsertColumnLeftCommand.Execute(null));
		TableElement right = TableCommandsTests.After(designer => designer.InsertColumnRightCommand.Execute(null));
		TableElement above = TableCommandsTests.After(designer => designer.InsertRowAboveCommand.Execute(null));
		TableElement below = TableCommandsTests.After(designer => designer.InsertRowBelowCommand.Execute(null));

		// Assert: the text is the body row's second cell
		Assert.True(EditCommands.IsEmptyText(left.Rows[0].Cells[1].Content));
		Assert.True(EditCommands.IsEmptyText(right.Rows[0].Cells[2].Content));
		Assert.True(EditCommands.IsEmptyText(right.Header[0].Cells[2].Content));
		Assert.True(EditCommands.IsEmptyText(above.Rows[0].Cells[0].Content));
		Assert.True(EditCommands.IsEmptyText(below.Rows[1].Cells[0].Content));
	}

	[Fact]
	public void GivenACellsTextChosenWhenItsColumnOrRowIsDeletedThenThatOneGoes()
	{
		// Act
		TableElement column = TableCommandsTests.After(designer => designer.DeleteColumnCommand.Execute(null));
		TableElement row = TableCommandsTests.After(designer => designer.DeleteRowCommand.Execute(null));

		// Assert
		Assert.Single(column.Columns);
		Assert.Equal("Item", ((PlainTextRun)((TextElement)Assert.Single(column.Header[0].Cells).Content).Runs[0]).Text);
		Assert.Empty(row.Rows);
		Assert.Single(row.Header);
	}

	[Fact]
	public void GivenTheTableChosenWhenItsCommandsAreAskedForThenOnlyThoseWithAPlaceCanRun()
	{
		// Arrange
		DocumentDesignerViewModel designer = TableCommandsTests.Designer();
		designer.Choose(TableCommandsTests.Table);

		// Act and assert
		Assert.True(designer.IsInTable);
		Assert.True(designer.InsertColumnRightCommand.CanExecute(null));
		Assert.False(designer.DeleteColumnCommand.CanExecute(null));
		Assert.False(designer.DeleteRowCommand.CanExecute(null));
		designer.InsertColumnRightCommand.Execute(null);
		Assert.Equal(OutlineTarget.TableColumn(TableCommandsTests.Table, 2), designer.SelectedNode?.Target);
		designer.DeleteCommand.Execute(null);
		designer.DeleteCommand.Execute(null);
		Assert.False(designer.DeleteCommand.CanExecute(null));
		designer.Choose(ElementPath.Root(DesignPart.Content).Child(0));
		Assert.False(designer.IsInTable);
	}

	[Fact]
	public void GivenACellsTextChosenWhenTheParentIsChosenThenItGoesOutByCellRowAndTable()
	{
		// Arrange
		DocumentDesignerViewModel designer = TableCommandsTests.Designer();
		designer.Choose(TableCommandsTests.Table.Child(3));
		List<OutlineTarget?> chosen = new List<OutlineTarget?>();

		// Act
		for (int step = 0; step < 3; step++)
		{
			designer.ChooseParentCommand.Execute(null);
			chosen.Add(designer.SelectedNode?.Target);
		}

		// Assert
		Assert.Equal([OutlineTarget.TableCell(TableCommandsTests.Table.Child(3)), OutlineTarget.TableRow(TableCommandsTests.Table, TableSection.Body, 0), OutlineTarget.Element(TableCommandsTests.Table)], chosen);
	}

	[Fact]
	public async Task GivenACellsPaddingWhenClickedThenTheCellIsChosenWithItsSpansAndOutlined()
	{
		// Arrange
		DocumentDesignerViewModel designer = TableCommandsTests.Designer();
		await designer.Canvas.RedrawAsync(TimeSpan.Zero);
		ElementPath content = TableCommandsTests.Table.Child(3);
		designer.Change(document => document.With(TableCommandsTests.Table, (TableElement)document.Get(TableCommandsTests.Table) with { CellPadding = Edges.All(Length.FromMillimeters(3)) }));
		await designer.Canvas.RedrawAsync(TimeSpan.Zero);
		ElementBox cell = designer.Canvas.Pages[0].Cells.First(box => box.Path.Equals(content));

		// Act
		designer.Canvas.ChooseAt(0, cell.X + 1, cell.Y + 1);

		// Assert
		Assert.Equal(OutlineTarget.TableCell(content), designer.SelectedNode?.Target);
		Assert.Equal([DesignerStrings.PropertyColumnSpan, DesignerStrings.PropertyRowSpan], designer.PropertyGroups.SelectMany(group => group.Editors).Select(editor => editor.Name));
		Assert.Equal((cell.X, cell.Y, cell.Width, cell.Height), TableCommandsTests.Place(Assert.Single(designer.Canvas.SelectedPartOn(0))));
	}

	[Fact]
	public async Task GivenAColumnChosenWhenItsEdgeIsDraggedThenItStaysChosenAndTheTableCannotMove()
	{
		// Arrange
		DocumentDesignerViewModel designer = TableCommandsTests.Designer();
		designer.Choose(TableCommandsTests.Table.Child(3));
		designer.ChooseColumnCommand.Execute(null);
		await designer.Canvas.RedrawAsync(TimeSpan.Zero);
		double[] widths = designer.Canvas.SelectedColumns(0)!.Select(column => column.Width).ToArray();

		// Act
		CanvasHandles handles = designer.Canvas.SelectedHandles();
		designer.Canvas.MoveSelectedColumnEdge(widths, 0, -20);

		// Assert
		Assert.Equal(CanvasHandles.Columns, handles);
		Assert.Equal(OutlineTarget.TableColumn(TableCommandsTests.Table, 1), designer.SelectedNode?.Target);
		Assert.NotEqual(1, ((TableElement)designer.Document.Get(TableCommandsTests.Table)).Columns[1].Width.Share);
	}

	[Fact]
	public void GivenAListWhenItIsDroppedOutsideATableThenItsColumnsAreAskedForAndTheTableMadeInOneStep()
	{
		// Arrange
		(DocumentDesignerViewModel designer, ModelField lines) = TableCommandsTests.WithModel();
		int asked = 0;
		designer.MakingTable += (_, _) => asked++;

		// Act
		designer.UseFieldAt(lines, ElementPath.Root(DesignPart.Content));
		MakeTableViewModel choice = designer.MakeTable!;
		choice.Columns[0].IsChosen = false;
		choice.MakeCommand.Execute(null);

		// Assert
		Assert.Equal(1, asked);
		Assert.True(choice.CanRepeat);
		Assert.Null(designer.MakeTable);
		TableElement table = (TableElement)designer.Document.Get(ElementPath.Root(DesignPart.Content).Child(4));
		Assert.Equal("Lines", table.Rows[0].Repeat);
		Assert.Single(table.Columns);
		designer.UndoCommand.Execute(null);
		Assert.Equal(4, ElementTree.Children(designer.Document.Content).Count);
	}

	[Fact]
	public void GivenAListWhenItIsDroppedInATableOrRepeatIsChosenThenItRepeats()
	{
		// Arrange
		(DocumentDesignerViewModel inTable, ModelField lines) = TableCommandsTests.WithModel();
		(DocumentDesignerViewModel onPanel, ModelField again) = TableCommandsTests.WithModel();

		// Act
		inTable.UseFieldAt(lines, TableCommandsTests.Table.Child(0));
		onPanel.UseFieldAt(again, ElementPath.Root(DesignPart.Content));
		MakeTableViewModel choice = onPanel.MakeTable!;

		foreach (MakeTableColumnViewModel column in choice.Columns)
		{
			column.IsChosen = false;
		}

		bool canMake = choice.MakeCommand.CanExecute(null);
		choice.RepeatCommand.Execute(null);

		// Assert
		Assert.Null(inTable.MakeTable);
		Assert.Equal("Lines", ((TableElement)inTable.Document.Get(TableCommandsTests.Table)).Header[0].Repeat);
		Assert.False(canMake);
		Assert.Equal("Lines", onPanel.Document.Content.Repeat);
	}

	/// <summary>Runs a command with the body row's second cell's text chosen.</summary>
	/// <param name="run">Runs it.</param>
	/// <returns>The table after it.</returns>
	private static TableElement After(Action<DocumentDesignerViewModel> run)
	{
		DocumentDesignerViewModel designer = TableCommandsTests.Designer();
		designer.Choose(TableCommandsTests.Table.Child(3));
		run(designer);

		return (TableElement)designer.Document.Get(TableCommandsTests.Table);
	}

	/// <summary>Gets a box's place and size.</summary>
	/// <param name="box">The box.</param>
	/// <returns>Its left, top, width and height.</returns>
	private static (double, double, double, double) Place(ElementBox box)
	{
		return (box.X, box.Y, box.Width, box.Height);
	}

	/// <summary>Makes the designer with the sample open.</summary>
	/// <returns>The designer.</returns>
	private static DocumentDesignerViewModel Designer()
	{
		return new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
	}

	/// <summary>Makes the designer with a model whose list is Lines.</summary>
	/// <returns>The designer and the list.</returns>
	private static (DocumentDesignerViewModel Designer, ModelField Lines) WithModel()
	{
		DocumentDesignerViewModel designer = TableCommandsTests.Designer();
		using MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes(ModelSamples.Order));
		designer.OpenModelDescription(stream, "shop.lpdm");

		return (designer, ModelSamples.Field(designer.Model, "Lines"));
	}
}
