using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// The designer: the document being edited, its outline, the chosen item's properties, the canvas, and the edits
/// with their undo and redo (ADR 0081, D1, D4, D5 and D7). Each edit makes a new document, checked as a template's
/// is before it's kept.
/// </summary>
internal sealed partial class DocumentDesignerViewModel : ObservableObject, ICanvasEditor
{
	/// <summary>The parts, in the order they're checked.</summary>
	private static readonly DesignPart[] Parts = [DesignPart.Header, DesignPart.Content, DesignPart.Footer];

	/// <summary>The outline's top item, the document, updated in place after each change.</summary>
	private readonly OutlineNodeViewModel root;

	/// <summary>Undo and redo.</summary>
	private readonly EditHistory history = new EditHistory();

	/// <summary>The document as last opened or saved, to tell whether it has changed since.</summary>
	private DesignDocument saved;

	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentDesignerViewModel"/> class, editing a document.
	/// </summary>
	/// <param name="document">The document.</param>
	public DocumentDesignerViewModel(DesignDocument document)
		: this(document, DocumentDesignerViewModel.RedrawDelay)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentDesignerViewModel"/> class, editing a document, with the
	/// pages drawn again a time after each change.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="redrawDelay">How long after a change the pages are drawn again, so typing doesn't draw every
	/// key.</param>
	public DocumentDesignerViewModel(DesignDocument document, TimeSpan redrawDelay)
	{
		ArgumentNullException.ThrowIfNull(document);

		this.Document = document;
		this.saved = document;
		this.root = new OutlineNodeViewModel(Editing.Outline.For(document));
		this.Outline = [this.root];
		this.Canvas = new CanvasViewModel(document, this, redrawDelay);
		this.StartModel();
		this.SelectedNode = this.root;
	}

	/// <summary>Gets how long after a change the pages are drawn again: about 100 ms (ADR 0081, D6).</summary>
	public static TimeSpan RedrawDelay { get; } = TimeSpan.FromMilliseconds(100);

	/// <summary>Raised when the document changes, by an edit or by opening another.</summary>
	public event EventHandler? DocumentChanged;

	/// <summary>Gets the document as it now is.</summary>
	public DesignDocument Document { get; private set; }

	/// <summary>Gets the canvas, which shows the document's pages as they print.</summary>
	public CanvasViewModel Canvas { get; }

	/// <summary>Gets the outline: one item, the document, with its parts and their elements below it.</summary>
	public ObservableCollection<OutlineNodeViewModel> Outline { get; }

	/// <summary>Gets the chosen item's properties, under their headings.</summary>
	public ObservableCollection<PropertyGroupViewModel> PropertyGroups { get; } = new ObservableCollection<PropertyGroupViewModel>();

	/// <summary>Gets or sets the item chosen in the outline, or <see langword="null"/> for none.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(HasSelection))]
	public partial OutlineNodeViewModel? SelectedNode { get; set; }

	/// <summary>Gets a value indicating whether the document has changed since it was opened or saved.</summary>
	[ObservableProperty]
	public partial bool IsModified { get; private set; }

	/// <summary>Gets why the last edit from the toolbar, the keyboard or a drag was refused, or <see langword="null"/>.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(HasEditError))]
	public partial string? EditError { get; private set; }

	/// <summary>Gets a value indicating whether an item is chosen.</summary>
	public bool HasSelection
	{
		get
		{
			return this.SelectedNode is not null;
		}
	}

	/// <summary>Gets a value indicating whether the last edit was refused.</summary>
	public bool HasEditError
	{
		get
		{
			return this.EditError is not null;
		}
	}

	/// <summary>Gets the chosen element's path, or <see langword="null"/> when the document or a table row is chosen.</summary>
	private ElementPath? ChosenElement
	{
		get
		{
			return this.SelectedNode?.Target is { Kind: OutlineTargetKind.Element, Path: ElementPath path } ? path : null;
		}
	}

	/// <summary>Gets what's chosen, the document when nothing is.</summary>
	private OutlineTarget ChosenTarget
	{
		get
		{
			return this.SelectedNode?.Target ?? OutlineTarget.Document;
		}
	}

	/// <summary>
	/// Opens another document in place of this one, with the document chosen, nothing changed and nothing to undo.
	/// </summary>
	/// <param name="document">The document.</param>
	public void Open(DesignDocument document)
	{
		ArgumentNullException.ThrowIfNull(document);

		this.history.Clear();
		this.saved = document;
		this.Show(new EditResult(document, OutlineTarget.Document), rebuild: true);
		this.Canvas.Hovered = null;
	}

	/// <summary>
	/// Records that the document as it now is has been saved.
	/// </summary>
	public void MarkSaved()
	{
		this.saved = this.Document;
		this.IsModified = false;
	}

	/// <summary>
	/// Changes a property of what's chosen, if the change can be made and the result can print. What's chosen stays,
	/// and its editors show the new values.
	/// </summary>
	/// <param name="edit">Makes the new document from the current one.</param>
	/// <returns>Why the change was refused, or <see langword="null"/> if it was made.</returns>
	public string? Change(Func<DesignDocument, DesignDocument> edit)
	{
		ArgumentNullException.ThrowIfNull(edit);

		return this.Apply(document => new EditResult(edit(document), this.ChosenTarget), rebuild: false);
	}

	/// <summary>
	/// Makes an edit, if it can be made and the result can print, and chooses what it says.
	/// </summary>
	/// <param name="edit">Makes the new document, and what's chosen in it, from the current one.</param>
	/// <returns>Why the edit was refused, or <see langword="null"/> if it was made; also kept in
	/// <see cref="EditError"/>.</returns>
	public string? Edit(Func<DesignDocument, EditResult> edit)
	{
		ArgumentNullException.ThrowIfNull(edit);

		string? error = this.Apply(edit, rebuild: true);
		this.EditError = error;

		return error;
	}

	/// <summary>
	/// Moves an element dragged in the outline onto another, or copies it there: before or after it in its list, or into
	/// it, last.
	/// </summary>
	/// <param name="dragged">The item dragged.</param>
	/// <param name="target">The item it's dropped on.</param>
	/// <param name="position">Where, against that item.</param>
	/// <param name="copy">Whether to put a copy there, as dragging with Ctrl does, leaving the element where it is.</param>
	/// <returns>Whether it was moved or copied.</returns>
	public bool Drop(OutlineNodeViewModel dragged, OutlineNodeViewModel target, DropPosition position, bool copy = false)
	{
		ArgumentNullException.ThrowIfNull(dragged);
		ArgumentNullException.ThrowIfNull(target);

		if (this.DropPlace(dragged, target, position) is not (ElementPath from, ElementPath into, int index))
		{
			return false;
		}

		return this.Edit(document => copy ? EditCommands.CopyTo(document, from, into, index) : EditCommands.Move(document, from, into, index)) is null;
	}

	/// <summary>
	/// Gets whether an element can be dropped on an item at a position, and where it would go.
	/// </summary>
	/// <param name="dragged">The item dragged.</param>
	/// <param name="target">The item it would be dropped on.</param>
	/// <param name="position">Where, against that item.</param>
	/// <returns>The element, the list's container and the index in it, or <see langword="null"/> if it can't go
	/// there.</returns>
	public (ElementPath From, ElementPath Into, int Index)? DropPlace(OutlineNodeViewModel dragged, OutlineNodeViewModel target, DropPosition position)
	{
		ArgumentNullException.ThrowIfNull(dragged);
		ArgumentNullException.ThrowIfNull(target);

		if (dragged.Target is not { Kind: OutlineTargetKind.Element, Path: ElementPath from } || from.IsRoot
			|| target.Target is not { Kind: OutlineTargetKind.Element, Path: ElementPath onto } || EditCommands.IsWithin(onto, from))
		{
			return null;
		}

		if (position == DropPosition.Into)
		{
			DocumentElement container = this.Document.Get(onto);

			return EditCommands.IsList(container) ? (from, onto, ElementTree.Children(container).Count) : null;
		}

		if (onto.IsRoot || !EditCommands.IsList(this.Document.Get(onto.Parent())))
		{
			return null;
		}

		int index = onto.Indexes[^1] + (position == DropPosition.After ? 1 : 0);

		return (from, onto.Parent(), index);
	}

	/// <inheritdoc/>
	public void Choose(ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(path);

		OutlineTarget target = OutlineTarget.Element(path);
		this.root.Reveal(target);

		if (this.root.Find(target) is OutlineNodeViewModel node)
		{
			this.SelectedNode = node;
		}
	}

	/// <inheritdoc/>
	public CanvasHandles HandlesOf(ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(path);

		DocumentElement element = this.Document.Get(path);

		if (!path.IsRoot && this.Document.Get(path.Parent()) is AbsoluteElement)
		{
			return CanvasHandles.Move | CanvasHandles.Width | CanvasHandles.Height;
		}

		// A part's top element has nowhere else to go
		CanvasHandles flows = path.IsRoot ? CanvasHandles.None : CanvasHandles.Reorder;

		return element switch
		{
			SizeElement  => CanvasHandles.Width | CanvasHandles.Height | flows,
			TableElement => CanvasHandles.Columns | flows,
			_            => flows,
		};
	}

	/// <inheritdoc/>
	public void Reorder(ElementPath path, ElementPath into, int index, bool copy)
	{
		ArgumentNullException.ThrowIfNull(path);
		ArgumentNullException.ThrowIfNull(into);

		this.Edit(document => copy ? EditCommands.CopyTo(document, path, into, index) : EditCommands.Move(document, path, into, index));
	}

	/// <inheritdoc/>
	public void Move(ElementPath path, double across, double down, bool snap)
	{
		ArgumentNullException.ThrowIfNull(path);

		if (this.PlacedItem(path) is not (AbsoluteElement absolute, int index))
		{
			return;
		}

		AbsoluteItem item = absolute.Items[index];
		double x = item.X.Millimeters + Length.FromPoints(across).Millimeters;
		double y = item.Y.Millimeters + Length.FromPoints(down).Millimeters;

		if (snap)
		{
			x = Snapping.Start(x, item.Width?.Millimeters ?? 0, DocumentDesignerViewModel.Edges(absolute, index, horizontal: true));
			y = Snapping.Start(y, item.Height?.Millimeters ?? 0, DocumentDesignerViewModel.Edges(absolute, index, horizontal: false));
		}
		else
		{
			x = Math.Round(x, 1);
			y = Math.Round(y, 1);
		}

		this.Edit(document => EditCommands.PlaceItem(document, path, Length.FromMillimeters(x), Length.FromMillimeters(y)));
	}

	/// <inheritdoc/>
	public void Size(ElementPath path, double? width, double? height, bool snap)
	{
		ArgumentNullException.ThrowIfNull(path);

		if (this.PlacedItem(path) is (AbsoluteElement absolute, int index))
		{
			AbsoluteItem item = absolute.Items[index];
			double right = item.X.Millimeters + Length.FromPoints(width ?? (item.Width ?? Length.Zero).Points).Millimeters;
			double bottom = item.Y.Millimeters + Length.FromPoints(height ?? (item.Height ?? Length.Zero).Points).Millimeters;

			if (snap)
			{
				right = Snapping.Start(right, 0, DocumentDesignerViewModel.Edges(absolute, index, horizontal: true));
				bottom = Snapping.Start(bottom, 0, DocumentDesignerViewModel.Edges(absolute, index, horizontal: false));
			}

			Length newWidth = Length.FromMillimeters(Math.Round(right - item.X.Millimeters, 1));
			Length newHeight = Length.FromMillimeters(Math.Round(bottom - item.Y.Millimeters, 1));
			this.Edit(document => EditCommands.SizeItem(document, path, newWidth, newHeight));

			return;
		}

		// A size element's, to the half millimetre, or the grid when snapping
		double step = snap ? Snapping.Grid : 0.5;
		Length? rounded(double? points)
		{
			return points is double value ? Length.FromMillimeters(Math.Round(Length.FromPoints(value).Millimeters / step) * step) : null;
		}

		this.Edit(document => EditCommands.Resize(document, path, rounded(width), rounded(height)));
	}

	/// <inheritdoc/>
	public void MoveColumnEdge(ElementPath table, IReadOnlyList<double> widths, int edge, double by)
	{
		this.Edit(document => EditCommands.MoveColumnEdge(document, table, widths, edge, by));
	}

	/// <summary>
	/// Shows the chosen item's properties.
	/// </summary>
	/// <param name="value">The chosen item, or <see langword="null"/>.</param>
	partial void OnSelectedNodeChanged(OutlineNodeViewModel? value)
	{
		this.ShowProperties(value);
		this.UpdateCommands();
	}

	/// <summary>
	/// Inserts a new element after what's chosen, or into it when it holds a list.
	/// </summary>
	/// <param name="kind">The kind of element.</param>
	[RelayCommand]
	private void Insert(NewElementKind kind)
	{
		this.Edit(document => EditCommands.Insert(document, this.ChosenTarget, NewElements.Make(kind)));
	}

	/// <summary>
	/// Inserts a new element before the chosen one, as the menu on the canvas and the outline does.
	/// </summary>
	/// <param name="kind">The kind of element.</param>
	[RelayCommand(CanExecute = nameof(IsElementChosen))]
	private void InsertBefore(NewElementKind kind)
	{
		this.InsertAt(DropPosition.Before, kind);
	}

	/// <summary>
	/// Inserts a new element after the chosen one.
	/// </summary>
	/// <param name="kind">The kind of element.</param>
	[RelayCommand(CanExecute = nameof(IsElementChosen))]
	private void InsertAfter(NewElementKind kind)
	{
		this.InsertAt(DropPosition.After, kind);
	}

	/// <summary>
	/// Inserts a new element into the chosen one, last, when it holds a list.
	/// </summary>
	/// <param name="kind">The kind of element.</param>
	[RelayCommand(CanExecute = nameof(IsListChosen))]
	private void InsertInto(NewElementKind kind)
	{
		this.InsertAt(DropPosition.Into, kind);
	}

	/// <summary>
	/// Chooses what holds the chosen element, or the table of the chosen row.
	/// </summary>
	[RelayCommand(CanExecute = nameof(HasParent))]
	private void ChooseParent()
	{
		OutlineTarget target = this.ChosenTarget;

		if (target is { Kind: OutlineTargetKind.TableRow, Path: ElementPath table })
		{
			this.Choose(table);
		}
		else if (target.Path is { IsRoot: false } path)
		{
			this.Choose(path.Parent());
		}
	}

	/// <summary>
	/// Inserts an empty row before the chosen table row.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsTableRowChosen))]
	private void AddRowAbove()
	{
		if (this.ChosenTarget is { Kind: OutlineTargetKind.TableRow, Path: ElementPath table } target)
		{
			this.Edit(document => EditCommands.InsertRow(document, table, target.Section, target.Row - 1));
		}
	}

	/// <summary>
	/// Inserts a new element against the chosen one.
	/// </summary>
	/// <param name="position">Where, against it.</param>
	/// <param name="kind">The kind of element.</param>
	private void InsertAt(DropPosition position, NewElementKind kind)
	{
		if (this.ChosenElement is ElementPath path)
		{
			this.Edit(document => EditCommands.InsertAt(document, path, position, NewElements.Make(kind)));
		}
	}

	/// <summary>
	/// Gives the document a header.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanAddHeader))]
	private void AddHeader()
	{
		this.Edit(document => EditCommands.AddPart(document, DesignPart.Header));
	}

	/// <summary>
	/// Gives the document a footer.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanAddFooter))]
	private void AddFooter()
	{
		this.Edit(document => EditCommands.AddPart(document, DesignPart.Footer));
	}

	/// <summary>
	/// Wraps the chosen element in a decoration.
	/// </summary>
	/// <param name="kind">The decoration.</param>
	[RelayCommand(CanExecute = nameof(IsElementChosen))]
	private void Wrap(WrapKind kind)
	{
		if (this.ChosenElement is ElementPath path)
		{
			this.Edit(document => EditCommands.Wrap(document, path, kind));
		}
	}

	/// <summary>
	/// Takes the chosen decoration away, leaving what it wrapped.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanUnwrap))]
	private void Unwrap()
	{
		if (this.ChosenElement is ElementPath path)
		{
			this.Edit(document => EditCommands.Unwrap(document, path));
		}
	}

	/// <summary>
	/// Deletes the chosen element, or table row.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanDelete))]
	private void Delete()
	{
		OutlineTarget target = this.ChosenTarget;

		if (target is { Kind: OutlineTargetKind.TableRow, Path: ElementPath table })
		{
			this.Edit(document => EditCommands.DeleteRow(document, table, target.Section, target.Row));
		}
		else if (target.Path is ElementPath path)
		{
			this.Edit(document => EditCommands.Delete(document, path));
		}
	}

	/// <summary>
	/// Puts a copy of the chosen element after it.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsElementChosen))]
	private void Duplicate()
	{
		if (this.ChosenElement is ElementPath path)
		{
			this.Edit(document => EditCommands.Duplicate(document, path));
		}
	}

	/// <summary>
	/// Moves the chosen element up its list.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsInList))]
	private void MoveUp()
	{
		if (this.ChosenElement is ElementPath path)
		{
			this.Edit(document => EditCommands.MoveBy(document, path, -1));
		}
	}

	/// <summary>
	/// Moves the chosen element down its list.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsInList))]
	private void MoveDown()
	{
		if (this.ChosenElement is ElementPath path)
		{
			this.Edit(document => EditCommands.MoveBy(document, path, 1));
		}
	}

	/// <summary>
	/// Inserts an empty row after the chosen table row, or last in the chosen table's body.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsTableChosen))]
	private void AddRow()
	{
		OutlineTarget target = this.ChosenTarget;

		if (this.ChosenTable() is not (ElementPath table, TableElement element))
		{
			return;
		}

		(TableSection section, int after) = target.Kind == OutlineTargetKind.TableRow ? (target.Section, target.Row) : (TableSection.Body, element.Rows.Count - 1);
		this.Edit(document => EditCommands.InsertRow(document, table, section, after));
	}

	/// <summary>
	/// Adds a column to the chosen table, last.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsTableChosen))]
	private void AddColumn()
	{
		// The table, or its row, stays chosen: a column has no item of its own in the outline
		if (this.ChosenTable() is (ElementPath table, _) && this.SelectedNode is { Target: OutlineTarget chosen })
		{
			this.Edit(document => EditCommands.AddColumn(document, table) with { Selection = chosen });
		}
	}

	/// <summary>
	/// Takes the chosen table's last column away.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsTableChosen))]
	private void RemoveColumn()
	{
		// The table, or its row, stays chosen: a column has no item of its own in the outline
		if (this.ChosenTable() is (ElementPath table, _) && this.SelectedNode is { Target: OutlineTarget chosen })
		{
			this.Edit(document => EditCommands.RemoveColumn(document, table) with { Selection = chosen });
		}
	}

	/// <summary>
	/// Goes back to the document before the last edit, with what was chosen then.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanUndo))]
	private void Undo()
	{
		this.Show(this.history.Undo(new EditResult(this.Document, this.ChosenTarget)), rebuild: true);
		this.EditError = null;
	}

	/// <summary>
	/// Makes the edit undone last again.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanRedo))]
	private void Redo()
	{
		this.Show(this.history.Redo(new EditResult(this.Document, this.ChosenTarget)), rebuild: true);
		this.EditError = null;
	}

	/// <summary>
	/// Hides why the last edit was refused.
	/// </summary>
	[RelayCommand]
	private void DismissEditError()
	{
		this.EditError = null;
	}

	/// <summary>Gets a value indicating whether there's an edit to undo.</summary>
	/// <returns>Whether there is.</returns>
	private bool CanUndo()
	{
		return this.history.CanUndo;
	}

	/// <summary>Gets a value indicating whether there's an edit to redo.</summary>
	/// <returns>Whether there is.</returns>
	private bool CanRedo()
	{
		return this.history.CanRedo;
	}

	/// <summary>Gets a value indicating whether the document has no header.</summary>
	/// <returns>Whether it has none.</returns>
	private bool CanAddHeader()
	{
		return this.Document.Header is null;
	}

	/// <summary>Gets a value indicating whether the document has no footer.</summary>
	/// <returns>Whether it has none.</returns>
	private bool CanAddFooter()
	{
		return this.Document.Footer is null;
	}

	/// <summary>Gets a value indicating whether an element is chosen.</summary>
	/// <returns>Whether one is.</returns>
	private bool IsElementChosen()
	{
		return this.ChosenElement is not null;
	}

	/// <summary>Gets a value indicating whether the chosen element is a decoration.</summary>
	/// <returns>Whether it is.</returns>
	private bool CanUnwrap()
	{
		return this.ChosenElement is ElementPath path && this.Document.Get(path) is DecorationElement;
	}

	/// <summary>Gets a value indicating whether an element or a table row is chosen.</summary>
	/// <returns>Whether one is.</returns>
	private bool CanDelete()
	{
		return this.ChosenTarget.Kind != OutlineTargetKind.Document;
	}

	/// <summary>Gets a value indicating whether the chosen element is in a list, so it can move up and down it.</summary>
	/// <returns>Whether it is.</returns>
	private bool IsInList()
	{
		return this.ChosenElement is { IsRoot: false } path && EditCommands.IsList(this.Document.Get(path.Parent()));
	}

	/// <summary>Gets a value indicating whether the chosen element holds a list, which an element can go into.</summary>
	/// <returns>Whether it does.</returns>
	private bool IsListChosen()
	{
		return this.ChosenElement is ElementPath path && EditCommands.IsList(this.Document.Get(path));
	}

	/// <summary>Gets a value indicating whether the chosen element is held by another, or a table's row is chosen.</summary>
	/// <returns>Whether it is.</returns>
	private bool HasParent()
	{
		return this.ChosenTarget.Kind == OutlineTargetKind.TableRow || this.ChosenElement is { IsRoot: false };
	}

	/// <summary>Gets a value indicating whether a table's row is chosen.</summary>
	/// <returns>Whether one is.</returns>
	private bool IsTableRowChosen()
	{
		return this.ChosenTarget.Kind == OutlineTargetKind.TableRow && this.ChosenTable() is not null;
	}

	/// <summary>Gets a value indicating whether a table or one of its rows is chosen.</summary>
	/// <returns>Whether one is.</returns>
	private bool IsTableChosen()
	{
		return this.ChosenTable() is not null;
	}

	/// <summary>
	/// Gets the chosen table, or the table of the chosen row.
	/// </summary>
	/// <returns>Its path and the table, or <see langword="null"/>.</returns>
	private (ElementPath Path, TableElement Table)? ChosenTable()
	{
		return this.ChosenTarget.Path is ElementPath path && this.ChosenTarget.Exists(this.Document) && this.Document.Get(path) is TableElement table
			? (path, table)
			: null;
	}

	/// <summary>
	/// Makes an edit, if it can be made and the result can print, recording the state before it for undo.
	/// </summary>
	/// <param name="edit">The edit.</param>
	/// <param name="rebuild">Whether the properties are shown afresh, rather than refreshed.</param>
	/// <returns>Why it was refused, or <see langword="null"/>.</returns>
	private string? Apply(Func<DesignDocument, EditResult> edit, bool rebuild)
	{
		EditResult result;

		try
		{
			result = edit(this.Document);

			foreach (DesignPart part in DocumentDesignerViewModel.Parts)
			{
				result.Document.Validate(part);
			}
		}
		catch (Exception exception) when (exception is ArgumentException or FormatException or InvalidOperationException)
		{
			return string.Format(CultureInfo.CurrentCulture, DesignerStrings.ChangeRefused, exception.Message);
		}

		// An edit that changes nothing, such as moving the last element down, isn't a step to undo
		if (!ReferenceEquals(result.Document, this.Document))
		{
			this.history.Record(new EditResult(this.Document, this.ChosenTarget));
		}

		this.Show(result, rebuild);

		return null;
	}

	/// <summary>
	/// Shows a document, with an item chosen in it.
	/// </summary>
	/// <param name="state">The document and what's chosen.</param>
	/// <param name="rebuild">Whether the chosen item's properties are shown afresh, as after an edit that may have put
	/// another element in its place, rather than refreshed, as after a change to one of them.</param>
	private void Show(EditResult state, bool rebuild)
	{
		this.Document = state.Document;
		this.IsModified = !ReferenceEquals(state.Document, this.saved);
		this.root.Update(Editing.Outline.For(state.Document));
		this.RefreshModel();

		OutlineTarget target = state.Selection.Exists(state.Document) ? state.Selection : OutlineTarget.Document;
		this.root.Reveal(target);
		OutlineNodeViewModel node = this.root.Find(target) ?? this.root;

		if (!ReferenceEquals(node, this.SelectedNode))
		{
			this.SelectedNode = node;
		}
		else if (rebuild)
		{
			this.ShowProperties(node);
		}
		else
		{
			// A change to one property can change others, such as a paper size changing the margins
			foreach (PropertyEditorViewModel editor in this.PropertyGroups.SelectMany(group => group.Editors))
			{
				editor.Refresh(this.Document);
			}
		}

		this.Canvas.Selected = node.Target.Path;
		this.UpdateCommands();
		this.DocumentChanged?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Shows an item's properties, under their headings, and outlines it on the canvas.
	/// </summary>
	/// <param name="node">The item, or <see langword="null"/>.</param>
	private void ShowProperties(OutlineNodeViewModel? node)
	{
		this.PropertyGroups.Clear();

		// A table row is outlined as its table, which is what the canvas knows the place of
		this.Canvas.Selected = node?.Target.Path;

		if (node is null)
		{
			return;
		}

		IReadOnlyList<DesignProperty> properties = node.Target.Properties(this.Document);

		foreach (IGrouping<string, DesignProperty> group in properties.GroupBy(property => property.Group))
		{
			List<PropertyEditorViewModel> editors = group.Select(this.Editor).ToList();

			foreach (PropertyEditorViewModel editor in editors)
			{
				editor.Refresh(this.Document);
			}

			this.PropertyGroups.Add(new PropertyGroupViewModel(group.Key, editors));
		}
	}

	/// <summary>
	/// Tells the toolbar's buttons and the keys whether they can act on what's chosen now.
	/// </summary>
	private void UpdateCommands()
	{
		IRelayCommand[] commands =
		[
			this.UndoCommand, this.RedoCommand, this.AddHeaderCommand, this.AddFooterCommand, this.WrapCommand, this.UnwrapCommand,
			this.DeleteCommand, this.DuplicateCommand, this.MoveUpCommand, this.MoveDownCommand, this.AddRowCommand,
			this.AddColumnCommand, this.RemoveColumnCommand, this.UseFieldCommand, this.InsertBeforeCommand, this.InsertAfterCommand,
			this.InsertIntoCommand, this.ChooseParentCommand, this.AddRowAboveCommand,
		];

		foreach (IRelayCommand command in commands)
		{
			command.NotifyCanExecuteChanged();
		}
	}

	/// <summary>
	/// Finds a placed item's container, and the item's index in it.
	/// </summary>
	/// <param name="path">The item's content.</param>
	/// <returns>The container and the index, or <see langword="null"/> if the element isn't placed.</returns>
	private (AbsoluteElement Absolute, int Index)? PlacedItem(ElementPath path)
	{
		return !path.IsRoot && this.Document.Get(path.Parent()) is AbsoluteElement absolute ? (absolute, path.Indexes[^1]) : null;
	}

	/// <summary>
	/// Gets the edges a placed item snaps to: its container's, and the other items'.
	/// </summary>
	/// <param name="absolute">The container.</param>
	/// <param name="index">The item, which isn't its own edge.</param>
	/// <param name="horizontal">Whether the left and right edges, or the top and bottom.</param>
	/// <returns>The edges, in millimetres.</returns>
	private static IEnumerable<double> Edges(AbsoluteElement absolute, int index, bool horizontal)
	{
		yield return 0;

		if ((horizontal ? absolute.Width : absolute.Height) is Length size)
		{
			yield return size.Millimeters;
		}

		for (int other = 0; other < absolute.Items.Count; other++)
		{
			if (other == index)
			{
				continue;
			}

			AbsoluteItem item = absolute.Items[other];
			Length start = horizontal ? item.X : item.Y;
			yield return start.Millimeters;

			if ((horizontal ? item.Width : item.Height) is Length extent)
			{
				yield return start.Millimeters + extent.Millimeters;
			}
		}
	}

	/// <summary>
	/// Makes the editor for a property.
	/// </summary>
	/// <param name="property">The property.</param>
	/// <returns>Its editor.</returns>
	private PropertyEditorViewModel Editor(DesignProperty property)
	{
		return property switch
		{
			BooleanDesignProperty boolean => new BooleanPropertyEditorViewModel(boolean, this.Change),
			ChoiceDesignProperty choice   => new ChoicePropertyEditorViewModel(choice, this.Change),
			TextDesignProperty text       => new TextPropertyEditorViewModel(text, this.Change),
			_                             => throw new ArgumentException("A property of an unknown kind: " + property.GetType().Name, nameof(property)),
		};
	}
}
