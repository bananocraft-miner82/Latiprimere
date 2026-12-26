using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Fonts;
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

	/// <summary>What was cut or copied last, with its decorations, to paste; kept in the designer only.</summary>
	private DocumentElement? clipboard;

	/// <summary>The outline's top item, the document, updated in place after each change.</summary>
	private readonly OutlineNodeViewModel root;

	/// <summary>The colours used before in the properties panel, the latest first.</summary>
	private readonly ObservableCollection<RecentColor> recentColors = new ObservableCollection<RecentColor>();

	/// <summary>Whether an edit leaves the chosen element chosen, so the properties panel keeps its editors.</summary>
	private bool keepsEditors;

	/// <summary>Whether a number is being stepped by a key or a button held down.</summary>
	private bool isStepping;

	/// <summary>Whether it's been stepped since then, so the next step isn't one of its own to undo.</summary>
	private bool hasStepped;

	/// <summary>Undo and redo.</summary>
	private readonly EditHistory history = new EditHistory();

	/// <summary>The document as last opened or saved, to tell whether it has changed since.</summary>
	private DesignDocument saved;

	/// <summary>Whether the pages of the last document asked about lay out, so it's asked once for each.</summary>
	private (DesignDocument Document, bool LaysOut)? laysOut;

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
		this.Canvas.PropertyChanged += this.OnCanvasChanged;
		this.Toolbox = new ToolboxViewModel(this.InsertNew);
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

	/// <summary>Gets the toolbox, whose tiles insert elements (ADR 0081, D7 as amended on 2026-12-18).</summary>
	public ToolboxViewModel Toolbox { get; }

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
	/// Gets or sets what asks for a picture, as <b>Choose image…</b> does; the designer gives the system's own file
	/// picker, and tests a stand-in.
	/// </summary>
	internal IImagePicker? ImagePicker { get; set; }

	/// <summary>
	/// Gets or sets what asks for a font's file, as <b>Add font from file…</b> does; the designer gives the system's
	/// own file picker, and tests a stand-in.
	/// </summary>
	internal IFontPicker? FontPicker { get; set; }

	/// <summary>How many searches for the computer's fonts were started.</summary>
	private int fontSearches;

	/// <summary>Gets the computer's font families found, which the font list offers (ADR 0089, D10).</summary>
	internal IReadOnlyList<FoundFamily> FoundFonts { get; private set; } = [];

	/// <summary>
	/// Finds the computer's font families, in the background, then lists them in the font properties shown.
	/// </summary>
	/// <param name="find">Finds them: the system's font folders in the designer, and a stand-in in tests.</param>
	/// <returns>A task for it.</returns>
	internal async Task FindFontsAsync(Func<Task<IReadOnlyList<FoundFamily>>> find)
	{
		ArgumentNullException.ThrowIfNull(find);

		int search = ++this.fontSearches;
		IReadOnlyList<FoundFamily> found;

		try
		{
			found = await find().ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A font folder that can't be read leaves the list as it was
			return;
		}

		// A later search's families are the ones listed, whichever finishes first
		if (search != this.fontSearches)
		{
			return;
		}

		this.FoundFonts = found;

		foreach (FontPropertyEditorViewModel editor in this.PropertyGroups.SelectMany(group => group.Editors).OfType<FontPropertyEditorViewModel>())
		{
			editor.Refresh(this.Document);
		}
	}

	/// <summary>
	/// Does what a button in the properties panel does (ADR 0081, D7 as amended on 2026-12-20).
	/// </summary>
	/// <param name="action">The button.</param>
	/// <returns>A task for it.</returns>
	internal async Task RunAsync(ActionDesignProperty action)
	{
		ArgumentNullException.ThrowIfNull(action);

		ElementPath path = action.Path;

		switch (action.Action)
		{
			case DesignAction.ChooseImage when this.ImagePicker is IImagePicker picker:
				if (await picker.PickAsync().ConfigureAwait(true) is not byte[] bytes)
				{
					return;
				}

				if (DocumentDesignerViewModel.Picture(bytes, out string? why) is not DocumentImage picture)
				{
					this.EditError = why;

					return;
				}

				// An image of its own has no placeholder
				this.Edit(document => new EditResult(document.With(path, (ImageElement)document.Get(path) with { Image = picture, ImagePlaceholder = null }), OutlineTarget.Element(path)));
				break;

			case DesignAction.RemoveImage:
				this.Edit(document => new EditResult(document.With(path, (ImageElement)document.Get(path) with { Image = null, ImagePlaceholder = Placeholder.For("Image") }), OutlineTarget.Element(path)));
				break;
		}
	}

	/// <summary>
	/// Reads a picture from a PNG's or a JPEG's bytes.
	/// </summary>
	/// <param name="bytes">The bytes.</param>
	/// <param name="why">Why they can't be used, or <see langword="null"/>.</param>
	/// <returns>The picture, or <see langword="null"/> when they can't be.</returns>
	internal static DocumentImage? Picture(byte[] bytes, out string? why)
	{
		try
		{
			why = null;

			return DocumentImage.FromBytes(bytes);
		}
		catch (ArgumentException exception)
		{
			why = DesignerStrings.FormatImageUnreadable(exception.Message);

			return null;
		}
	}

	/// <summary>
	/// Changes a property that changes what's around the chosen element, such as its alignment: the element is found
	/// again where it is now and chosen, and the panel goes on with it there, keeping the editors that still apply, so
	/// focus stays in the one it's in (ADR 0081, D7 as amended on 2026-12-20).
	/// </summary>
	/// <param name="edit">Makes the new document from the current one.</param>
	/// <returns>Why the change was refused, or <see langword="null"/> if it was made.</returns>
	internal string? Restructure(Func<DesignDocument, DesignDocument> edit)
	{
		ArgumentNullException.ThrowIfNull(edit);

		OutlineTarget target = this.ChosenTarget;
		ElementPath? path = target is { Kind: OutlineTargetKind.Element } ? target.Path : null;
		DocumentElement? chosen = path is null ? null : this.Document.Get(path);
		ElementPath? outermost = path is null ? null : EditCommands.Wrapped(this.Document, path);

		// The element itself isn't changed, only what's around it, so it's found by the object; when its conditions
		// moved onto it, it's the element in the run, whose outermost place doesn't change
		string? error;
		this.keepsEditors = true;

		try
		{
			error = this.Apply(
				document =>
				{
					DesignDocument changed = edit(document);
					OutlineTarget found = chosen is not null && changed.Find(chosen) is ElementPath at ? OutlineTarget.Element(at)
						: outermost is not null && OutlineTarget.Element(outermost).Exists(changed) ? OutlineTarget.Element(Decorations.ElementOf(changed, outermost))
						: target;

					return new EditResult(changed, found);
				},
				rebuild: true);
		}
		finally
		{
			this.keepsEditors = false;
		}

		this.EditError = error;

		return error;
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
	/// Makes an edit from the pages, such as a drag or a key there, as <see cref="Edit"/> does, but refuses one that
	/// would leave pages that laid out unable to (ADR 0081, D7 as amended on 2026-12-19), such as an item made
	/// narrower than what's in it. The status line says why, as the drag or key just stops, rather than the pages
	/// showing an error. A document whose pages didn't lay out before can still be edited, to put it right.
	/// </summary>
	/// <param name="edit">Makes the new document, and what's chosen in it, from the current one.</param>
	/// <returns>Why the edit was refused, or <see langword="null"/> if it was made.</returns>
	public string? EditOnPages(Func<DesignDocument, EditResult> edit)
	{
		ArgumentNullException.ThrowIfNull(edit);

		string? noRoom = null;
		string? error = this.Edit(document =>
		{
			EditResult result = edit(document);

			if (!ReferenceEquals(result.Document, document) && this.LaysOut(document))
			{
				foreach (DesignPart part in DocumentDesignerViewModel.Parts)
				{
					result.Document.Validate(part);
				}

				noRoom = CanvasLayout.WhyNot(result.Document);

				if (noRoom is not null)
				{
					throw new InvalidOperationException(noRoom);
				}
			}

			return result;
		});

		if (noRoom is not null)
		{
			this.EditError = null;
			this.Canvas.Status = error;
		}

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

		if (dragged.Target is { Kind: OutlineTargetKind.Element, Path: ElementPath into } && target.Target.CellContent is ElementPath cell)
		{
			// Into a cell, unless it's in the element, or is where the element is already
			return position == DropPosition.Into && !EditCommands.IsWithin(cell, EditCommands.Wrapped(this.Document, into))
				? (into, cell.Parent(), cell.Indexes[^1])
				: null;
		}

		if (dragged.Target is not { Kind: OutlineTargetKind.Element, Path: ElementPath from }
			|| target.Target is not { Kind: OutlineTargetKind.Element, Path: ElementPath onto })
		{
			return null;
		}

		// The element moves with its decorations, so it can't go into them either
		ElementPath wrapped = EditCommands.Wrapped(this.Document, from);

		if (wrapped.IsRoot || EditCommands.IsWithin(onto, wrapped))
		{
			return null;
		}

		if (position == DropPosition.Into)
		{
			DocumentElement container = this.Document.Get(onto);

			return EditCommands.IsList(container) ? (from, onto, ElementTree.Children(container).Count) : null;
		}

		// Beside an element is beside its decorations, in the list that holds them
		ElementPath beside = EditCommands.Wrapped(this.Document, onto);

		if (beside.IsRoot || !EditCommands.IsList(this.Document.Get(beside.Parent())))
		{
			return null;
		}

		int index = beside.Indexes[^1] + (position == DropPosition.After ? 1 : 0);

		return (from, beside.Parent(), index);
	}

	/// <inheritdoc/>
	public void Choose(ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(path);

		this.ChooseTarget(this.ElementTarget(OutlineTarget.Element(path)));
	}

	/// <inheritdoc/>
	public CanvasHandles HandlesOf(ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(path);

		DocumentElement element = this.Document.Get(path);

		// A fit-inside image with a picture keeps its proportions, so it's sized only from its corners
		CanvasHandles proportional = DocumentDesignerViewModel.KeepsProportions(element) ? CanvasHandles.Proportional : CanvasHandles.None;

		if (this.PlacedItem(path) is not null)
		{
			return CanvasHandles.Move | CanvasHandles.Width | CanvasHandles.Height | proportional;
		}

		// An element moves with its decorations; a part's top element, and a placed item, have nowhere else to go
		ElementPath wrapped = EditCommands.Wrapped(this.Document, path);
		bool stays = wrapped.IsRoot || Panels.IsPlaced(this.Document.Get(wrapped.Parent()));
		CanvasHandles flows = stays ? CanvasHandles.None : CanvasHandles.Reorder;

		// Any element but a part's top sizes through the size element around it, or a new one (ADR 0081, D7 as
		// amended on 2026-12-19); a page break has no size
		CanvasHandles sizes = element is SizeElement || (!path.IsRoot && element is not PageBreakElement)
			? CanvasHandles.Width | CanvasHandles.Height | proportional
			: CanvasHandles.None;

		// A table's columns and a row's items have edges between them to drag
		return element is TableElement || Panels.IsRow(element) ? CanvasHandles.Columns | sizes | flows : sizes | flows;
	}

	/// <inheritdoc/>
	public ElementPath SizedBy(ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(path);

		// With no size yet, what a new one would go around, which is drawn as big as it would be
		return this.PlacedItem(path) is not null ? EditCommands.Wrapped(this.Document, path) : EditCommands.SizedBy(this.Document, path) ?? Decorations.WhereNew(this.Document, path, DecorationSlot.Size);
	}

	/// <inheritdoc/>
	public void Unsize(ElementPath path, bool width, bool height)
	{
		ArgumentNullException.ThrowIfNull(path);

		if (this.PlacedItem(path) is null && EditCommands.SizedBy(this.Document, path) is not null)
		{
			this.EditOnPages(document => EditCommands.Unsize(document, path, width, height));
		}
	}

	/// <inheritdoc/>
	public void Reorder(ElementPath path, ElementPath into, int index, bool copy)
	{
		ArgumentNullException.ThrowIfNull(path);
		ArgumentNullException.ThrowIfNull(into);

		this.EditOnPages(document => copy ? EditCommands.CopyTo(document, path, into, index) : EditCommands.Move(document, path, into, index));
	}

	/// <inheritdoc/>
	public void Move(ElementPath path, double across, double down, bool snap)
	{
		ArgumentNullException.ThrowIfNull(path);

		if (this.PlacedItem(path) is not (PanelElement absolute, int index))
		{
			return;
		}

		PanelItem item = absolute.Items[index];
		double x = (item.X ?? Length.Zero).Millimeters + Length.FromPoints(across).Millimeters;
		double y = (item.Y ?? Length.Zero).Millimeters + Length.FromPoints(down).Millimeters;

		if (snap)
		{
			x = Snapping.Start(x, Panels.PlacedWidthOf(item)?.Millimeters ?? 0, DocumentDesignerViewModel.Edges(absolute, index, horizontal: true));
			y = Snapping.Start(y, item.Height?.Millimeters ?? 0, DocumentDesignerViewModel.Edges(absolute, index, horizontal: false));
		}
		else
		{
			x = Math.Round(x, 1);
			y = Math.Round(y, 1);
		}

		this.EditOnPages(document => EditCommands.PlaceItem(document, path, Length.FromMillimeters(x), Length.FromMillimeters(y)));
	}

	/// <inheritdoc/>
	public void Size(ElementPath path, double? width, double? height, bool snap, double left = 0, double top = 0)
	{
		ArgumentNullException.ThrowIfNull(path);

		if (this.PlacedItem(path) is (PanelElement absolute, int index))
		{
			// From a left or top handle the far edge stays put and the near one snaps; otherwise the far one snaps
			PanelItem item = absolute.Items[index];
			double x = (item.X ?? Length.Zero).Millimeters + Length.FromPoints(left).Millimeters;
			double y = (item.Y ?? Length.Zero).Millimeters + Length.FromPoints(top).Millimeters;
			double right = x + Length.FromPoints(width ?? (Panels.PlacedWidthOf(item) ?? Length.Zero).Points).Millimeters;
			double bottom = y + Length.FromPoints(height ?? (item.Height ?? Length.Zero).Points).Millimeters;

			if (snap)
			{
				List<double> across = DocumentDesignerViewModel.Edges(absolute, index, horizontal: true).ToList();
				List<double> down = DocumentDesignerViewModel.Edges(absolute, index, horizontal: false).ToList();
				x = left != 0 ? Math.Min(Snapping.Start(x, 0, across), right - 1) : x;
				y = top != 0 ? Math.Min(Snapping.Start(y, 0, down), bottom - 1) : y;
				right = left == 0 ? Snapping.Start(right, 0, across) : right;
				bottom = top == 0 ? Snapping.Start(bottom, 0, down) : bottom;
			}

			// A fit-inside image keeps only its width, its height following the picture
			x = Math.Round(x, 1);
			y = Math.Round(y, 1);
			Length newWidth = Length.FromMillimeters(Math.Round(right - x, 1));
			Length? newHeight = DocumentDesignerViewModel.KeepsProportions(this.Document.Get(path)) ? null : Length.FromMillimeters(Math.Round(bottom - y, 1));
			this.EditOnPages(document => EditCommands.SizeItem(document, path, newWidth, newHeight, Length.FromMillimeters(x), Length.FromMillimeters(y)));

			return;
		}

		// A size element's, to the tenth of a millimetre, as a placed item's, or the grid when snapping
		double step = snap ? Snapping.Grid : 0.1;
		Length? rounded(double? points)
		{
			return points is double value ? Length.FromMillimeters(Math.Round(Length.FromPoints(value).Millimeters / step) * step) : null;
		}

		// A row's height is the least it has, so what's in it is never cut off; a fit-inside image keeps only its width,
		// its height following the picture, so its box is the picture drawn
		bool proportions = DocumentDesignerViewModel.KeepsProportions(this.Document.Get(path));
		this.EditOnPages(document => EditCommands.SizeAround(document, path, rounded(width), proportions ? null : rounded(height), least: Panels.IsRow(document.Get(path)), widthOnly: proportions));
	}

	/// <inheritdoc/>
	public void MoveColumnEdge(ElementPath table, IReadOnlyList<double> widths, int edge, double by)
	{
		// A table's row, column or cell stays chosen as the edge beside it moves
		OutlineTarget chosen = this.ChosenTarget;

		this.EditOnPages(document => (Panels.IsRow(document.Get(table))
			? EditCommands.MoveItemEdge(document, table, widths, edge, by)
			: EditCommands.MoveColumnEdge(document, table, widths, edge, by)) with { Selection = chosen });
	}

	/// <summary>
	/// Shows the chosen item's properties.
	/// </summary>
	/// <param name="value">The chosen item, or <see langword="null"/>.</param>
	partial void OnSelectedNodeChanged(OutlineNodeViewModel? value)
	{
		this.ShowProperties(value, keep: this.keepsEditors);
		this.UpdateCommands();
	}

	/// <summary>
	/// Inserts a new element after what's chosen, or into it when it holds a list, as the toolbox does.
	/// </summary>
	/// <param name="kind">The kind of element.</param>
	/// <returns>Whether it was inserted; if not, <see cref="EditError"/> says why.</returns>
	public bool InsertNew(NewElementKind kind)
	{
		OutlineTarget at = this.ChosenTarget;

		return this.PlaceNew(kind, document => EditCommands.Insert(document, at, NewElements.Make(kind, document)));
	}

	/// <summary>
	/// Inserts a new element after what's chosen, or into it when it holds a list.
	/// </summary>
	/// <param name="kind">The kind of element.</param>
	[RelayCommand]
	private void Insert(NewElementKind kind)
	{
		this.InsertNew(kind);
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

		if (target.CellContent is ElementPath content)
		{
			TableCellLocation cell = ElementTree.Locate((TableElement)this.Document.Get(target.Path!), content.Indexes[^1]);
			this.ChooseTarget(OutlineTarget.TableRow(target.Path!, cell.Section, cell.Row));
		}
		else if (target is { Kind: OutlineTargetKind.TableRow or OutlineTargetKind.TableColumn, Path: ElementPath table })
		{
			this.Choose(table);
		}
		else if (target.Path is ElementPath path && EditCommands.Wrapped(this.Document, path) is { IsRoot: false } wrapped)
		{
			// What holds the element's decorations, never one of them; in a table, its cell
			if (this.Document.Get(wrapped.Parent()) is TableElement)
			{
				this.ChooseCell(wrapped);
			}
			else
			{
				this.Choose(wrapped.Parent());
			}
		}
	}

	/// <summary>
	/// Turns what's to be chosen into the element it's in or at, as a decoration is never chosen (ADR 0081, D7 as
	/// amended on 2026-12-20, decorations as properties).
	/// </summary>
	/// <param name="target">What's to be chosen.</param>
	/// <returns>The element's target, or the target as it was when it isn't an element's.</returns>
	internal OutlineTarget ElementTarget(OutlineTarget target)
	{
		ArgumentNullException.ThrowIfNull(target);

		return target is { Kind: OutlineTargetKind.Element, Path: ElementPath path } && target.Exists(this.Document)
			? OutlineTarget.Element(Decorations.ElementOf(this.Document, path))
			: target;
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
			this.Edit(document => EditCommands.InsertAt(document, path, position, NewElements.Make(kind, document)));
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
	/// Deletes the chosen element, or table row.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanDelete))]
	private void Delete()
	{
		OutlineTarget target = this.ChosenTarget;

		if (target is { Kind: OutlineTargetKind.TableRow, Path: ElementPath table })
		{
			this.Edit(document => TableEdits.DeleteRow(document, table, target.Section, target.Index));
		}
		else if (target is { Kind: OutlineTargetKind.TableColumn, Path: ElementPath of })
		{
			this.Edit(document => TableEdits.DeleteColumn(document, of, target.Index));
		}
		else if (target.CellContent is ElementPath content)
		{
			// The cell stays, emptied
			this.Edit(document => EditCommands.Delete(document, content));
		}
		else if (target.Path is ElementPath path)
		{
			this.Edit(document => EditCommands.Delete(document, path));
		}
	}

	/// <summary>
	/// Keeps a copy of the chosen element, with its decorations, to paste (ADR 0081, D7 as amended): in the designer only,
	/// never on the system clipboard.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsElementChosen))]
	private void Copy()
	{
		if (this.ChosenElement is ElementPath path)
		{
			this.Keep(path, DesignerStrings.FormatClipboardCopied);
		}
	}

	/// <summary>
	/// Keeps a copy of the chosen element, with its decorations, to paste, and deletes it, as one step to undo.
	/// </summary>
	[RelayCommand(CanExecute = nameof(IsElementChosen))]
	private void Cut()
	{
		if (this.ChosenElement is ElementPath path)
		{
			this.Keep(path, DesignerStrings.FormatClipboardCut);
			this.Edit(document => EditCommands.Delete(document, path));
		}
	}

	/// <summary>
	/// Puts a copy of what was cut or copied where a new element would go: into the chosen list, last, or after the
	/// chosen element.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanPaste))]
	private void Paste()
	{
		// A new copy each time, so each paste, and everything in it, is found and chosen as itself
		if (this.clipboard is DocumentElement kept)
		{
			OutlineTarget at = this.ChosenTarget;
			this.Edit(document => EditCommands.Insert(document, at, ElementTree.Copy(kept)));
		}
	}

	/// <summary>
	/// Keeps the element at a place, with its decorations, and says so.
	/// </summary>
	/// <param name="path">The element.</param>
	/// <param name="say">Makes the words, from the element's name.</param>
	private void Keep(ElementPath path, Func<string, string> say)
	{
		this.clipboard = this.Document.Get(EditCommands.Wrapped(this.Document, path));
		this.Canvas.Status = say(DropPlaces.Label(this.clipboard));
		this.PasteCommand.NotifyCanExecuteChanged();
	}

	/// <summary>Gets a value indicating whether something was cut or copied to paste.</summary>
	/// <returns>Whether it was.</returns>
	private bool CanPaste()
	{
		return this.clipboard is not null;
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
	/// Goes back to the document before the last edit, with what was chosen then.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanUndo))]
	private void Undo()
	{
		this.GoTo(this.history.Undo(new EditResult(this.Document, this.ChosenTarget)));
	}

	/// <summary>
	/// Makes the edit undone last again.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanRedo))]
	private void Redo()
	{
		this.GoTo(this.history.Redo(new EditResult(this.Document, this.ChosenTarget)));
	}

	/// <summary>
	/// Shows the document as it was, or was again. The panel's editors that still apply are kept, so the focus stays in
	/// a number undone from its own box.
	/// </summary>
	/// <param name="state">The document, and what was chosen in it.</param>
	private void GoTo(EditResult state)
	{
		this.keepsEditors = true;

		try
		{
			this.Show(state, rebuild: true);
		}
		finally
		{
			this.keepsEditors = false;
		}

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

	/// <summary>Gets a value indicating whether an element or a table row is chosen.</summary>
	/// <returns>Whether one is.</returns>
	private bool CanDelete()
	{
		// A table keeps its last column
		return this.ChosenTarget.Kind == OutlineTargetKind.TableColumn ? this.CanDeleteColumn() : this.ChosenTarget.Kind != OutlineTargetKind.Document;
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

	/// <summary>Gets a value indicating whether the chosen element can be aligned in its space.</summary>
	/// <returns>Whether it can.</returns>
	private bool CanAlign()
	{
		return this.ChosenElement is ElementPath path && Alignments.CanAlign(this.Document, path);
	}

	/// <summary>
	/// Places the chosen element across its space: left, centre, right, or filling it (ADR 0081, D7 as amended on
	/// 2026-12-20).
	/// </summary>
	/// <param name="alignment">Where.</param>
	[RelayCommand(CanExecute = nameof(CanAlign))]
	private void AlignAcross(ElementAlignment alignment)
	{
		if (this.ChosenElement is ElementPath path)
		{
			this.Edit(document => Alignments.SetAcross(document, path, alignment));
		}
	}

	/// <summary>
	/// Places the chosen element down its space: top, middle or bottom.
	/// </summary>
	/// <param name="alignment">Where.</param>
	[RelayCommand(CanExecute = nameof(CanAlign))]
	private void AlignDown(VerticalAlignment alignment)
	{
		if (this.ChosenElement is ElementPath path)
		{
			this.Edit(document => Alignments.SetDown(document, path, alignment));
		}
	}

	/// <summary>Gets a value indicating whether the chosen element is a placed item with another drawn over it.</summary>
	/// <returns>Whether it is.</returns>
	private bool CanComeForward()
	{
		return this.PlaceInOrder() is (int index, int count) && index < count - 1;
	}

	/// <summary>Gets a value indicating whether the chosen element is a placed item with another drawn under it.</summary>
	/// <returns>Whether it is.</returns>
	private bool CanGoBackward()
	{
		return this.PlaceInOrder() is (> 0, _);
	}

	/// <summary>
	/// Finds the chosen element in the order its panel's placed items are drawn.
	/// </summary>
	/// <returns>Its place in it, and how many there are, or <see langword="null"/> when it isn't placed.</returns>
	private (int Index, int Count)? PlaceInOrder()
	{
		if (this.ChosenElement is not ElementPath path || !Panels.HoldsPlaced(this.Document, path))
		{
			return null;
		}

		ElementPath wrapped = EditCommands.Wrapped(this.Document, path);

		return (wrapped.Indexes[^1], ((PanelElement)this.Document.Get(wrapped.Parent())).Items.Count);
	}

	/// <summary>
	/// Draws the chosen placed item over all the others (ADR 0081, D7 as amended on 2026-12-20, the Panel).
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanComeForward))]
	private void BringToFront()
	{
		this.Order(DrawingOrder.ToFront);
	}

	/// <summary>
	/// Draws the chosen placed item over the next one.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanComeForward))]
	private void BringForward()
	{
		this.Order(DrawingOrder.Forward);
	}

	/// <summary>
	/// Draws the chosen placed item under the one before.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanGoBackward))]
	private void SendBackward()
	{
		this.Order(DrawingOrder.Backward);
	}

	/// <summary>
	/// Draws the chosen placed item under all the others.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanGoBackward))]
	private void SendToBack()
	{
		this.Order(DrawingOrder.ToBack);
	}

	/// <summary>
	/// Moves the chosen placed item in its panel's drawing order.
	/// </summary>
	/// <param name="order">Where it goes.</param>
	private void Order(DrawingOrder order)
	{
		if (this.ChosenElement is ElementPath path)
		{
			this.Edit(document => EditCommands.Order(document, path, order));
		}
	}

	/// <summary>Gets a value indicating whether the chosen element is held by another, or a table's row is chosen.</summary>
	/// <returns>Whether it is.</returns>
	private bool HasParent()
	{
		return this.ChosenTarget.Kind is OutlineTargetKind.TableRow or OutlineTargetKind.TableCell or OutlineTargetKind.TableColumn
			|| (this.ChosenElement is ElementPath path && !EditCommands.Wrapped(this.Document, path).IsRoot);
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
			// Nor is each step of a number while its key or button is held, but the first
			if (!this.isStepping || !this.hasStepped)
			{
				this.history.Record(new EditResult(this.Document, this.ChosenTarget));
			}

			this.hasStepped = this.isStepping;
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

		OutlineTarget target = state.Selection.Exists(state.Document) ? this.ElementTarget(state.Selection) : OutlineTarget.Document;
		this.root.Reveal(target);
		OutlineNodeViewModel node = this.root.Find(target) ?? this.root;

		if (!ReferenceEquals(node, this.SelectedNode))
		{
			this.SelectedNode = node;
		}
		else
		{
			// A change to one property can change others, such as a paper size changing the margins, and which there
			// are, such as a text's formats when a placeholder is typed in it
			this.ShowProperties(node, keep: !rebuild || this.keepsEditors);
		}

		this.SelectOnCanvas(node.Target);
		this.UpdateCommands();
		this.DocumentChanged?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Shows again what the panel only tells of the pages, such as how wide an item is there, once they're drawn.
	/// </summary>
	/// <param name="sender">The canvas.</param>
	/// <param name="e">What changed.</param>
	private void OnCanvasChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName != nameof(CanvasViewModel.Pages))
		{
			return;
		}

		foreach (PropertyEditorViewModel editor in this.PropertyGroups.SelectMany(group => group.Editors).Where(editor => editor.IsReadOnly))
		{
			editor.Refresh(this.Document);
		}
	}

	/// <summary>
	/// Outlines what's chosen on the canvas: an element, or a table's row, column or cell in its table.
	/// </summary>
	/// <param name="target">What's chosen.</param>
	private void SelectOnCanvas(OutlineTarget? target)
	{
		this.Canvas.SelectedPart = target is { Kind: OutlineTargetKind.TableRow or OutlineTargetKind.TableColumn or OutlineTargetKind.TableCell } ? target : null;
		this.Canvas.Selected = target?.Path;
	}

	/// <summary>
	/// Shows an item's properties, under their headings, and outlines it on the canvas.
	/// </summary>
	/// <param name="node">The item, or <see langword="null"/>.</param>
	/// <param name="keep">Whether the item is the one shown now, so the editors that still apply are kept, with the
	/// focus in one of them, rather than made afresh.</param>
	private void ShowProperties(OutlineNodeViewModel? node, bool keep)
	{
		if (!keep)
		{
			this.PropertyGroups.Clear();
		}

		this.SelectOnCanvas(node?.Target);

		if (node is null)
		{
			this.PropertyGroups.Clear();

			return;
		}

		PageMeasures page = new PageMeasures { SlotWidth = this.Canvas.WidthInRow, ColumnWidth = this.Canvas.WidthOfColumn, Size = this.Canvas.SizeOf, Places = this.Canvas.PlacesIn };
		IGrouping<string, DesignProperty>[] groups = node.Target.Properties(this.Document, page).GroupBy(property => property.Group).ToArray();

		for (int index = 0; index < groups.Length; index++)
		{
			string name = groups[index].Key;

			DocumentDesignerViewModel.Place(
				this.PropertyGroups,
				index,
				group => group.Name == name,
				() => new PropertyGroupViewModel(name, new ObservableCollection<PropertyEditorViewModel>()));

			this.ShowEditors(this.PropertyGroups[index].Editors, groups[index].ToArray());
		}

		while (this.PropertyGroups.Count > groups.Length)
		{
			this.PropertyGroups.RemoveAt(this.PropertyGroups.Count - 1);
		}
	}

	/// <summary>
	/// Shows a heading's properties, keeping the editors that can go on with them.
	/// </summary>
	/// <param name="editors">The heading's editors.</param>
	/// <param name="properties">Its properties.</param>
	private void ShowEditors(ObservableCollection<PropertyEditorViewModel> editors, DesignProperty[] properties)
	{
		for (int index = 0; index < properties.Length; index++)
		{
			DesignProperty property = properties[index];

			if (DocumentDesignerViewModel.Place(editors, index, editor => editor.CanEdit(property), () => this.Editor(property)))
			{
				editors[index].EditInstead(property, this.ChangeFor(property));
			}

			editors[index].Refresh(this.Document);
		}

		while (editors.Count > properties.Length)
		{
			editors.RemoveAt(editors.Count - 1);
		}
	}

	/// <summary>
	/// Puts what's wanted at a place in a list: what's already there, or later, with what's between taken out, or else
	/// a new one.
	/// </summary>
	/// <typeparam name="T">What the list holds.</typeparam>
	/// <param name="list">The list.</param>
	/// <param name="index">The place.</param>
	/// <param name="isWanted">Whether one in the list is what's wanted.</param>
	/// <param name="make">Makes a new one.</param>
	/// <returns>Whether one in the list was kept.</returns>
	private static bool Place<T>(ObservableCollection<T> list, int index, Func<T, bool> isWanted, Func<T> make)
	{
		for (int found = index; found < list.Count; found++)
		{
			if (isWanted(list[found]))
			{
				for (; found > index; found--)
				{
					list.RemoveAt(index);
				}

				return true;
			}
		}

		list.Insert(index, make());

		return false;
	}

	/// <summary>
	/// Tells the toolbar's buttons and the keys whether they can act on what's chosen now.
	/// </summary>
	private void UpdateCommands()
	{
		IRelayCommand[] commands =
		[
			this.UndoCommand, this.RedoCommand, this.AddHeaderCommand, this.AddFooterCommand, this.CopyCommand, this.CutCommand, this.PasteCommand,
			this.DeleteCommand, this.DuplicateCommand, this.MoveUpCommand, this.MoveDownCommand,
			this.InsertColumnLeftCommand, this.InsertColumnRightCommand, this.InsertRowAboveCommand, this.InsertRowBelowCommand,
			this.DeleteColumnCommand, this.DeleteRowCommand, this.ChooseColumnCommand, this.ChooseRowCommand, this.ChooseTableCommand,
			this.UseFieldCommand, this.InsertBeforeCommand, this.InsertAfterCommand,
			this.InsertIntoCommand, this.ChooseParentCommand, this.MoveToCommand, this.AlignAcrossCommand,
			this.AlignDownCommand, this.BringToFrontCommand, this.BringForwardCommand, this.SendBackwardCommand, this.SendToBackCommand,
		];

		foreach (IRelayCommand command in commands)
		{
			command.NotifyCanExecuteChanged();
		}

		this.OnPropertyChanged(nameof(this.IsInTable));
	}

	/// <summary>
	/// Gets whether an element keeps its proportions when it's sized: a fit-inside image with a picture (ADR 0081, D7
	/// as amended on 2026-12-20).
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>Whether it does.</returns>
	internal static bool KeepsProportions(DocumentElement element)
	{
		return element is ImageElement { Fit: ImageFit.Contain, Image: { PixelWidth: > 0, PixelHeight: > 0 } };
	}

	/// <summary>
	/// Gets whether a document's pages lay out, remembering the answer for the last one asked about.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>Whether they do.</returns>
	private bool LaysOut(DesignDocument document)
	{
		if (this.laysOut is not { } known || !ReferenceEquals(known.Document, document))
		{
			known = (document, CanvasLayout.WhyNot(document) is null);
			this.laysOut = known;
		}

		return known.LaysOut;
	}

	/// <summary>
	/// Finds a placed item's container, and the item's index in it: an item of a panel placing its items absolutely
	/// that doesn't fill it.
	/// </summary>
	/// <param name="path">The item's content.</param>
	/// <returns>The container and the index, or <see langword="null"/> if the element isn't placed.</returns>
	private (PanelElement Absolute, int Index)? PlacedItem(ElementPath path)
	{
		// An item holds an element with its decorations
		ElementPath wrapped = EditCommands.Wrapped(this.Document, path);

		return !wrapped.IsRoot && this.Document.Get(wrapped.Parent()) is PanelElement { Mode: PanelMode.Absolute } absolute && !absolute.Items[wrapped.Indexes[^1]].Fill
			? (absolute, wrapped.Indexes[^1])
			: null;
	}

	/// <summary>
	/// Gets the edges a placed item snaps to: its container's left and top, and the other placed items'.
	/// </summary>
	/// <param name="absolute">The container.</param>
	/// <param name="index">The item, which isn't its own edge.</param>
	/// <param name="horizontal">Whether the left and right edges, or the top and bottom.</param>
	/// <returns>The edges, in millimetres.</returns>
	private static IEnumerable<double> Edges(PanelElement absolute, int index, bool horizontal)
	{
		yield return 0;

		for (int other = 0; other < absolute.Items.Count; other++)
		{
			if (other == index)
			{
				continue;
			}

			PanelItem item = absolute.Items[other];

			if (item.Fill)
			{
				continue;
			}

			Length start = (horizontal ? item.X : item.Y) ?? Length.Zero;
			yield return start.Millimeters;

			if ((horizontal ? Panels.PlacedWidthOf(item) : item.Height) is Length extent)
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
			BooleanDesignProperty boolean => new BooleanPropertyEditorViewModel(boolean, this.ChangeFor(boolean)),
			FontDesignProperty font       => new FontPropertyEditorViewModel(font, this.ChangeFor(font), () => this.FoundFonts, () => this.FontPicker),
			ChoiceDesignProperty choice   => new ChoicePropertyEditorViewModel(choice, this.ChangeFor(choice)),
			ActionDesignProperty action   => new ActionPropertyEditorViewModel(action, this.Change, this.RunAsync),

			// A typed property's editor is made for the sort of value it takes
			TextDesignProperty { IsReadOnly: false, Input: NumberInput } number => new NumberPropertyEditorViewModel(number, this.ChangeFor(number)),
			TextDesignProperty { IsReadOnly: false, Input: EdgesInput } edges   => new EdgesPropertyEditorViewModel(edges, this.ChangeFor(edges)),
			TextDesignProperty { IsReadOnly: false, Input: ColorInput } colour  => new ColorPropertyEditorViewModel(colour, this.ChangeFor(colour), this.recentColors),
			TextDesignProperty { IsReadOnly: false, Input: PathInput } path     => new PathPropertyEditorViewModel(path, this.ChangeFor(path), () => this.Model),
			TextDesignProperty { IsReadOnly: false, Input: FormatInput } format => new FormatPropertyEditorViewModel(format, this.ChangeFor(format), () => this.Model),
			TextDesignProperty text       => new TextPropertyEditorViewModel(text, this.ChangeFor(text)),
			_                             => throw new ArgumentException("A property of an unknown kind: " + property.GetType().Name, nameof(property))
		};
	}

	/// <summary>
	/// Gets how a property's editor changes the document: shown afresh, for a property that changes what's around the
	/// element, or else in place.
	/// </summary>
	/// <param name="property">The property.</param>
	/// <returns>The change.</returns>
	private Func<Func<DesignDocument, DesignDocument>, string?> ChangeFor(DesignProperty property)
	{
		Func<Func<DesignDocument, DesignDocument>, string?> change = property.Restructures ? this.Restructure : this.Change;

		// A size with too little room is refused, as a drag stops there, rather than the pages showing an error
		return property is TextDesignProperty { Input: NumberInput or EdgesInput } or { NeedsRoom: true }
			? edit => change(document => this.WithRoom(document, edit(document)))
			: change;
	}

	/// <summary>
	/// Refuses an edit that would leave pages that laid out unable to. A document whose pages didn't lay out before can
	/// still be edited, to put it right.
	/// </summary>
	/// <param name="before">The document before the edit.</param>
	/// <param name="after">The document after it.</param>
	/// <returns>The document after it.</returns>
	/// <exception cref="InvalidOperationException">There's no room; the message says what for.</exception>
	private DesignDocument WithRoom(DesignDocument before, DesignDocument after)
	{
		if (ReferenceEquals(before, after) || !this.LaysOut(before))
		{
			return after;
		}

		foreach (DesignPart part in DocumentDesignerViewModel.Parts)
		{
			after.Validate(part);
		}

		if (CanvasLayout.WhyNot(after) is string why)
		{
			throw new InvalidOperationException(why);
		}

		this.laysOut = (after, true);

		return after;
	}

	/// <summary>
	/// Starts a number being stepped, by a key or a button held down: all its steps are one to undo.
	/// </summary>
	public void StartStepping()
	{
		// A key held down is pressed again and again
		if (!this.isStepping)
		{
			this.isStepping = true;
			this.hasStepped = false;
		}
	}

	/// <summary>
	/// Ends it, when the key or the button is let go.
	/// </summary>
	public void EndStepping()
	{
		this.isStepping = false;
		this.hasStepped = false;
	}
}
