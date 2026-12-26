using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <content>
/// The table's commands, from anywhere in it, and tables made from a model's list (ADR 0081, VD-7h and VD-8 step 4).
/// </content>
internal sealed partial class DocumentDesignerViewModel
{
	/// <summary>Raised when a table is being made from a list, so its columns are asked for.</summary>
	public event EventHandler? MakingTable;

	/// <summary>Gets the choice of columns for a table being made from a list, or <see langword="null"/>.</summary>
	[ObservableProperty]
	public partial MakeTableViewModel? MakeTable { get; private set; }

	/// <summary>Gets a value indicating whether what's chosen is a table or in one, so the toolbar shows the table's
	/// commands.</summary>
	public bool IsInTable
	{
		get
		{
			return this.ChosenPlace() is not null;
		}
	}

	/// <inheritdoc/>
	public void ChooseCell(ElementPath content)
	{
		ArgumentNullException.ThrowIfNull(content);

		this.ChooseTarget(OutlineTarget.TableCell(content));
	}

	/// <summary>
	/// Asks for the columns of a table made from a list.
	/// </summary>
	/// <param name="list">The list.</param>
	/// <param name="at">The element it goes after, or the panel it goes in.</param>
	/// <param name="repeat">What could be repeated for the list instead, or <see langword="null"/>.</param>
	public void AskForTable(ModelField list, ElementPath at, OutlineTarget? repeat)
	{
		ArgumentNullException.ThrowIfNull(list);
		ArgumentNullException.ThrowIfNull(at);

		MakeTableViewModel asked = new MakeTableViewModel(
			list,
			values =>
			{
				string? error = this.EditOnPages(document => TableFromList.Make(document, at, this.model, list, values));
				this.Canvas.Status = error ?? DesignerStrings.FormatPlaced(this.KindName(NewElementKind.Table));
			},
			repeat is null ? null : () => this.UseField(list, repeat));

		asked.Done += (_, _) => this.MakeTable = null;
		this.MakeTable = asked;
		this.MakingTable?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Gets where in a table what's chosen is.
	/// </summary>
	/// <returns>The place, or <see langword="null"/> when it isn't in one.</returns>
	private TablePlace? ChosenPlace()
	{
		return this.AreSeveralChosen ? null : TablePlace.Of(this.Document, this.ChosenTarget);
	}

	/// <summary>
	/// Chooses an item of the outline, if it's there.
	/// </summary>
	/// <param name="target">What it stands for.</param>
	private void ChooseTarget(OutlineTarget target)
	{
		this.root.Reveal(target);

		if (this.root.Find(target) is not OutlineNodeViewModel node)
		{
			return;
		}

		if (this.AreSeveralChosen && ReferenceEquals(node, this.SelectedNode))
		{
			// The one chosen last already: only the others are let go
			this.ChooseSeveral([target.Path!], target.Path!);
		}
		else
		{
			this.SelectedNode = node;
		}
	}

	/// <summary>
	/// Inserts a column to the left of the chosen place, or first.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsInTable))]
	private void InsertColumnLeft()
	{
		if (this.ChosenPlace() is TablePlace place)
		{
			int at = place.Column ?? 0;
			this.Edit(document => TableEdits.InsertColumn(document, place.Table, at, at));
		}
	}

	/// <summary>
	/// Inserts a column to the right of the chosen place, or last.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsInTable))]
	private void InsertColumnRight()
	{
		if (this.ChosenPlace() is TablePlace place)
		{
			int at = place.Column is int column ? column + place.ColumnSpan : ((TableElement)this.Document.Get(place.Table)).Columns.Count;
			this.Edit(document => TableEdits.InsertColumn(document, place.Table, at, at - 1));
		}
	}

	/// <summary>
	/// Inserts a row above the chosen place, or first in the body.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsInTable))]
	private void InsertRowAbove()
	{
		if (this.ChosenPlace() is TablePlace place)
		{
			this.Edit(document => TableEdits.InsertRow(document, place.Table, place.Section, place.Row ?? 0));
		}
	}

	/// <summary>
	/// Inserts a row below the chosen place, or last in the body.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsInTable))]
	private void InsertRowBelow()
	{
		if (this.ChosenPlace() is TablePlace place)
		{
			int at = place.Row is int row ? row + place.RowSpan : ((TableElement)this.Document.Get(place.Table)).Rows.Count;
			this.Edit(document => TableEdits.InsertRow(document, place.Table, place.Section, at));
		}
	}

	/// <summary>
	/// Deletes the column the chosen place is in.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanDeleteColumn))]
	private void DeleteColumn()
	{
		if (this.ChosenPlace() is { Column: int column } place)
		{
			this.Edit(document => TableEdits.DeleteColumn(document, place.Table, column));
		}
	}

	/// <summary>
	/// Deletes the row the chosen place is in.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsInTableRow))]
	private void DeleteRow()
	{
		if (this.ChosenPlace() is { Row: int row } place)
		{
			this.Edit(document => TableEdits.DeleteRow(document, place.Table, place.Section, row));
		}
	}

	/// <summary>
	/// Chooses the column the chosen place is in, for its width and alignment.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsInTableColumn))]
	private void ChooseColumn()
	{
		if (this.ChosenPlace() is { Column: int column } place)
		{
			this.ChooseTarget(OutlineTarget.TableColumn(place.Table, column));
		}
	}

	/// <summary>
	/// Chooses the row the chosen place is in, for what it's repeated over.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsInTableRow))]
	private void ChooseRow()
	{
		if (this.ChosenPlace() is { Row: int row } place)
		{
			this.ChooseTarget(OutlineTarget.TableRow(place.Table, place.Section, row));
		}
	}

	/// <summary>
	/// Chooses the table the chosen place is in.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsInTable))]
	private void ChooseTable()
	{
		if (this.ChosenPlace() is TablePlace place)
		{
			this.Choose(place.Table);
		}
	}

	/// <summary>
	/// Asks for the columns of a table of the list chosen in the model panel, after what's chosen, or in it.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanMakeTable))]
	private void MakeTableOfField()
	{
		if (this.ModelPanel.SelectedField is ModelFieldViewModel field)
		{
			// From inside a table, it goes after that table
			ElementPath at = this.ChosenPlace()?.Table ?? this.ChosenTarget.Path ?? ElementPath.Root(DesignPart.Content);
			this.AskForTable(field.Field, at, null);
		}
	}

	/// <summary>Gets a value indicating whether the property chosen in the model panel is a list.</summary>
	/// <returns>Whether it is.</returns>
	private bool CanMakeTable()
	{
		return this.ModelPanel.IsListChosen;
	}

	/// <summary>Gets a value indicating whether what's chosen is in a table's row, or one.</summary>
	/// <returns>Whether it is.</returns>
	private bool IsInTableRow()
	{
		return this.ChosenPlace() is { Row: not null };
	}

	/// <summary>Gets a value indicating whether what's chosen is in a table's column, or one.</summary>
	/// <returns>Whether it is.</returns>
	private bool IsInTableColumn()
	{
		return this.ChosenPlace() is { Column: not null };
	}

	/// <summary>Gets a value indicating whether what's chosen is in a column the table can do without.</summary>
	/// <returns>Whether it is.</returns>
	private bool CanDeleteColumn()
	{
		return this.ChosenPlace() is { Column: not null } place && this.Document.Get(place.Table) is TableElement { Columns.Count: > 1 };
	}
}
