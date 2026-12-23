using CommunityToolkit.Mvvm.Input;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// Placing elements (ADR 0081, D7 as amended on 2026-12-18, and D12): a new one from the toolbox, dragged onto the
/// pages or the outline, or picked up and clicked on the pages; and a new or chosen one put where the keyboard's
/// arrow keys choose. The status line says where each would go, or why it can't.
/// </summary>
internal sealed partial class DocumentDesignerViewModel
{
	/// <summary>The keyboard's placing under way, or <see langword="null"/>.</summary>
	private KeyboardPlacing? placing;

	/// <summary>The last answer to whether a new element can go somewhere, kept as a drag asks again at each move.</summary>
	private (DesignDocument Document, NewElementKind Kind, ElementPath Into, int Index, CanvasDropKind DropKind, string? Why)? lastWhy;

	/// <summary>
	/// Raised when a new element is placed, from the toolbox, the pages, the outline or the keyboard, so the view can
	/// put the focus on its main property.
	/// </summary>
	public event EventHandler? NewElementPlaced;

	/// <summary>Gets a value indicating whether the keyboard is choosing where an element goes.</summary>
	public bool IsPlacing
	{
		get
		{
			return this.placing is not null;
		}
	}

	/// <inheritdoc/>
	public NewElementKind? Held
	{
		get
		{
			return this.Toolbox.Held?.Kind;
		}
	}

	/// <summary>
	/// Picks up a toolbox's tile, for the next click on the pages to put its element there.
	/// </summary>
	/// <param name="tile">The tile.</param>
	public void PickUp(ToolboxTileViewModel tile)
	{
		ArgumentNullException.ThrowIfNull(tile);

		this.Toolbox.Held = tile;
		this.Canvas.Pending = null;
		this.Canvas.Status = DesignerStrings.FormatDropHolding(tile.Name);
	}

	/// <inheritdoc/>
	public void PutDown()
	{
		if (this.Toolbox.Held is not null)
		{
			this.Toolbox.Held = null;
			this.Canvas.Pending = null;
			this.Canvas.Status = null;
		}
	}

	/// <inheritdoc/>
	public string? WhyNotNew(NewElementKind kind, CanvasDropTarget target)
	{
		ArgumentNullException.ThrowIfNull(target);

		if (this.lastWhy is { } last && ReferenceEquals(last.Document, this.Document) && last.Kind == kind
			&& last.Into.Equals(target.Into) && last.Index == target.Index && last.DropKind == target.Kind)
		{
			return last.Why;
		}

		string? why = DocumentDesignerViewModel.WhyNot(this.Document, document => DocumentDesignerViewModel.NewEdit(document, kind, target, snap: false));
		this.lastWhy = (this.Document, kind, target.Into, target.Index, target.Kind, why);

		return why;
	}

	/// <inheritdoc/>
	public bool PlaceNew(NewElementKind kind, CanvasDropTarget target, bool snap, DocumentImage? picture = null)
	{
		ArgumentNullException.ThrowIfNull(target);

		return this.PlaceNew(kind, document => DocumentDesignerViewModel.NewEdit(document, kind, target, snap, picture));
	}

	/// <summary>
	/// Finds whether a new element dragged onto an outline's item can go there, and the words that say where: before or
	/// after it, or into it, last. Against an element that isn't in a list, such as a table's cell's, the two are put in
	/// a column.
	/// </summary>
	/// <param name="kind">The kind of element.</param>
	/// <param name="target">The item.</param>
	/// <param name="position">Where, against it.</param>
	/// <returns>Whether it can go there, and where or why not; the words are <see langword="null"/> for an item that
	/// takes no element, as the document's.</returns>
	public (bool Can, string? Words) NewDropOnOutline(NewElementKind kind, OutlineNodeViewModel target, DropPosition position)
	{
		ArgumentNullException.ThrowIfNull(target);

		if (this.OutlineNewEdit(kind, target, position) is not (Func<DesignDocument, EditResult> edit, string words))
		{
			return (false, null);
		}

		return DocumentDesignerViewModel.WhyNot(this.Document, edit) is string why ? (false, why) : (true, words);
	}

	/// <summary>
	/// Puts a new element dragged onto an outline's item there.
	/// </summary>
	/// <param name="kind">The kind of element.</param>
	/// <param name="target">The item.</param>
	/// <param name="position">Where, against it.</param>
	/// <returns>Whether it was put there.</returns>
	public bool PlaceNewOnOutline(NewElementKind kind, OutlineNodeViewModel target, DropPosition position)
	{
		ArgumentNullException.ThrowIfNull(target);

		return this.OutlineNewEdit(kind, target, position) is (Func<DesignDocument, EditResult> edit, _) && this.PlaceNew(kind, edit);
	}

	/// <summary>
	/// Starts choosing where an element goes from the keyboard: a new one, or the chosen element, moved. The places
	/// are stepped through in the document's order, each drawn and said on the status line.
	/// </summary>
	/// <param name="kind">The kind of new element, or <see langword="null"/> to move the chosen one.</param>
	/// <returns>Whether it started: not when the chosen element can't move, or there's nowhere to go.</returns>
	public bool StartPlacing(NewElementKind? kind)
	{
		ElementPath? moving = null;

		if (kind is null)
		{
			if (!this.CanMoveTo())
			{
				return false;
			}

			// It moves with its decorations, so those are what can't go into themselves
			moving = EditCommands.Wrapped(this.Document, this.ChosenTarget.Path!);
		}

		string name = kind is NewElementKind made ? this.KindName(made) : DropPlaces.Label(this.Document.Get(this.ChosenTarget.Path!));
		IReadOnlyList<(ElementPath Into, int Index)> places = DropPlaces.All(this.Document, moving);

		this.PutDown();

		if (places.Count == 0)
		{
			this.Canvas.Status = DesignerStrings.FormatPlacingNowhere(name);

			return false;
		}

		int start = DropPlaces.Start(this.Document, places, moving ?? this.ChosenTarget.Path, moving is not null);
		this.placing = new KeyboardPlacing(kind, moving is null ? null : this.ChosenTarget.Path, name, places, start);
		this.ShowPlacing(intro: true);

		return true;
	}

	/// <summary>
	/// Steps to another place for the keyboard's placing.
	/// </summary>
	/// <param name="by">How many places on, back when negative.</param>
	public void StepPlacing(int by)
	{
		if (this.placing is KeyboardPlacing placing)
		{
			this.placing = placing with { At = Math.Clamp(placing.At + by, 0, placing.Places.Count - 1) };
			this.ShowPlacing(intro: false);
		}
	}

	/// <summary>
	/// Steps to the first or the last place for the keyboard's placing.
	/// </summary>
	/// <param name="last">Whether to go to the last, rather than the first.</param>
	public void StepPlacingTo(bool last)
	{
		if (this.placing is KeyboardPlacing placing)
		{
			this.placing = placing with { At = last ? placing.Places.Count - 1 : 0 };
			this.ShowPlacing(intro: false);
		}
	}

	/// <summary>
	/// Puts the element where the keyboard's placing is.
	/// </summary>
	/// <returns>Whether it was put there; if not, the status line says why.</returns>
	public bool FinishPlacing()
	{
		if (this.placing is not KeyboardPlacing placing)
		{
			return false;
		}

		this.EndPlacing();
		(ElementPath into, int index) = placing.Places[placing.At];

		if (placing.Kind is NewElementKind kind)
		{
			return this.PlaceNew(kind, document => EditCommands.InsertInto(document, into, index, NewElements.Make(kind, document)));
		}

		if (this.EditOnPages(document => EditCommands.Move(document, placing.Moving!, into, index)) is string error)
		{
			this.Canvas.Status = error;

			return false;
		}

		this.Canvas.Status = DesignerStrings.FormatPlaced(placing.Name);

		return true;
	}

	/// <summary>
	/// Stops the keyboard's placing, changing nothing.
	/// </summary>
	public void CancelPlacing()
	{
		if (this.placing is not null)
		{
			this.EndPlacing();
			this.Canvas.Status = DesignerStrings.PlacingStopped;
		}
	}

	/// <summary>
	/// Makes the edit that puts a new element where a drop on the canvas goes.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="kind">The kind of element.</param>
	/// <param name="target">Where.</param>
	/// <param name="snap">Whether a placed item snaps to the grid and the other items' edges.</param>
	/// <param name="picture">A new image's picture, or <see langword="null"/>.</param>
	/// <returns>The document with the element, chosen.</returns>
	private static EditResult NewEdit(DesignDocument document, NewElementKind kind, CanvasDropTarget target, bool snap, DocumentImage? picture = null)
	{
		DocumentElement element = picture is not null ? NewElements.Image(picture) : NewElements.Make(kind, document);

		if (target.Kind != CanvasDropKind.At || document.Get(target.Into) is not PanelElement { Mode: PanelMode.Absolute } absolute)
		{
			return EditCommands.InsertInto(document, target.Into, target.Index, element);
		}

		(double across, double down) = target.InContainer;
		double x = Length.FromPoints(across).Millimeters;
		double y = Length.FromPoints(down).Millimeters;

		if (snap)
		{
			// A new item is as wide as inserting makes it, and as tall as its content
			x = Snapping.Start(x, Panels.WidthPlaced(element).Millimeters, DocumentDesignerViewModel.Edges(absolute, -1, horizontal: true));
			y = Snapping.Start(y, 0, DocumentDesignerViewModel.Edges(absolute, -1, horizontal: false));
		}
		else
		{
			x = Math.Round(x, 1);
			y = Math.Round(y, 1);
		}

		return EditCommands.InsertPlaced(document, target.Into, element, Length.FromMillimeters(x), Length.FromMillimeters(y));
	}

	/// <summary>
	/// Tries an edit without making it, to see whether it would be refused.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="edit">The edit.</param>
	/// <returns>Why it would be refused, or <see langword="null"/>.</returns>
	private static string? WhyNot(DesignDocument document, Func<DesignDocument, EditResult> edit)
	{
		try
		{
			EditResult result = edit(document);

			foreach (DesignPart part in DocumentDesignerViewModel.Parts)
			{
				result.Document.Validate(part);
			}

			return null;
		}
		catch (Exception exception) when (exception is ArgumentException or FormatException or InvalidOperationException)
		{
			return exception.Message;
		}
	}

	/// <summary>
	/// Makes the edit for a new element dropped on an outline's item, and the words for where it goes.
	/// </summary>
	/// <param name="kind">The kind of element.</param>
	/// <param name="target">The item.</param>
	/// <param name="position">Where, against it.</param>
	/// <returns>The edit and the words, or <see langword="null"/> for an item that takes no element.</returns>
	private (Func<DesignDocument, EditResult> Edit, string Words)? OutlineNewEdit(NewElementKind kind, OutlineNodeViewModel target, DropPosition position)
	{
		if (target.Target.CellContent is ElementPath cell && target.Target.Exists(this.Document))
		{
			if (position != DropPosition.Into)
			{
				return null;
			}

			ElementPath table = cell.Parent();
			int at = cell.Indexes[^1];

			return (document => EditCommands.InsertInto(document, table, at, NewElements.Make(kind, document)), DropPlaces.Describe(this.Document, table, at));
		}

		if (target.Target is not { Kind: OutlineTargetKind.Element, Path: ElementPath onto } || !target.Target.Exists(this.Document))
		{
			return null;
		}

		DocumentElement element = this.Document.Get(onto);

		if (position == DropPosition.Into)
		{
			if (!EditCommands.IsList(element))
			{
				return null;
			}

			int count = ElementTree.Children(element).Count;

			return (document => EditCommands.InsertInto(document, onto, count, NewElements.Make(kind, document)), DropPlaces.Describe(this.Document, onto, count));
		}

		// Beside an element is beside its decorations
		bool after = position == DropPosition.After;
		ElementPath beside = EditCommands.Wrapped(this.Document, onto);

		if (!beside.IsRoot && EditCommands.IsList(this.Document.Get(beside.Parent())))
		{
			ElementPath parent = beside.Parent();
			int index = beside.Indexes[^1] + (after ? 1 : 0);

			return (document => EditCommands.InsertInto(document, parent, index, NewElements.Make(kind, document)), DropPlaces.Describe(this.Document, parent, index));
		}

		// A cell's empty text gives way to it
		string words = !beside.IsRoot && this.Document.Get(beside.Parent()) is TableElement && EditCommands.IsEmptyText(this.Document.Get(beside))
			? DropPlaces.Describe(this.Document, beside.Parent(), beside.Indexes[^1])
			: DropPlaces.DescribeWrap(this.Document, onto, after);

		return (document => EditCommands.InsertAt(document, onto, position, NewElements.Make(kind, document)), words);
	}

	/// <summary>
	/// Makes the edit that puts a new element somewhere, and says so.
	/// </summary>
	/// <param name="kind">The kind of element.</param>
	/// <param name="edit">The edit.</param>
	/// <returns>Whether it was made; if not, the status line says why.</returns>
	private bool PlaceNew(NewElementKind kind, Func<DesignDocument, EditResult> edit)
	{
		this.Toolbox.Held = null;
		this.Canvas.Pending = null;

		if (this.EditOnPages(edit) is string error)
		{
			this.Canvas.Status = error;

			return false;
		}

		// The element itself is chosen, inside the decorations it comes in, as an image in its size, as a click on the
		// pages chooses it, so the panel shows its own properties, as an image's Choose image…
		if (this.ChosenElement is ElementPath made)
		{
			ElementPath inner = made;

			while (this.Document.Get(inner) is DecorationElement)
			{
				inner = inner.Child(0);
			}

			if (!inner.Equals(made))
			{
				this.Choose(inner);
			}
		}

		this.Canvas.Status = DesignerStrings.FormatPlaced(this.KindName(kind));
		this.NewElementPlaced?.Invoke(this, EventArgs.Empty);

		return true;
	}

	/// <summary>
	/// Draws the keyboard's place, and says where it is.
	/// </summary>
	/// <param name="intro">Whether to say first what the keys do, as when it starts.</param>
	private void ShowPlacing(bool intro)
	{
		if (this.placing is not KeyboardPlacing placing)
		{
			return;
		}

		(ElementPath into, int index) = placing.Places[placing.At];
		string step = DesignerStrings.FormatPlacingStep(DropPlaces.Describe(this.Document, into, index), placing.At + 1, placing.Places.Count);

		this.Canvas.PendingFromKeyboard = true;
		this.Canvas.Pending = this.Canvas.Show(into, index);
		this.Canvas.Status = !intro ? step
			: placing.Kind is null ? DesignerStrings.FormatPlacingMove(placing.Name, step)
			: DesignerStrings.FormatPlacingNew(placing.Name, step);
	}

	/// <summary>
	/// Forgets the keyboard's placing, and stops drawing its place.
	/// </summary>
	private void EndPlacing()
	{
		this.placing = null;
		this.Canvas.PendingFromKeyboard = false;
		this.Canvas.Pending = null;
	}

	/// <summary>
	/// Gets the name of a kind of element, as its tile shows it.
	/// </summary>
	/// <param name="kind">The kind.</param>
	/// <returns>Its name.</returns>
	private string KindName(NewElementKind kind)
	{
		return this.Toolbox.AllTiles.First(tile => tile.Kind == kind).Name;
	}

	/// <summary>
	/// Starts choosing where the chosen element goes, from the keyboard.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanMoveTo))]
	private void MoveTo()
	{
		this.StartPlacing(null);
	}

	/// <summary>
	/// Gets a value indicating whether the chosen element can be moved to another place in a column or a row.
	/// </summary>
	/// <returns>Whether it flows, and isn't a part's top element.</returns>
	private bool CanMoveTo()
	{
		return this.ChosenTarget is { Kind: OutlineTargetKind.Element, Path: ElementPath path }
			&& this.ChosenTarget.Exists(this.Document)
			&& this.HandlesOf(path).HasFlag(CanvasHandles.Reorder);
	}

	/// <summary>
	/// The keyboard's placing under way.
	/// </summary>
	/// <param name="Kind">The kind of new element, or <see langword="null"/> when moving one.</param>
	/// <param name="Moving">The element moved, as chosen, inside its decorations, which move with it; or
	/// <see langword="null"/> for a new one.</param>
	/// <param name="Name">The element's name, as the status line says it.</param>
	/// <param name="Places">Where it can go, in the document's order.</param>
	/// <param name="At">The place it's at, in <paramref name="Places"/>.</param>
	private sealed record KeyboardPlacing(NewElementKind? Kind, ElementPath? Moving, string Name, IReadOnlyList<(ElementPath Into, int Index)> Places, int At);
}
