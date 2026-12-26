using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Fonts;
using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer;

/// <summary>
/// A visual designer for documents and templates, as an Avalonia control: the pages as they print, the outline of a
/// document's elements, a panel to change the chosen one's properties, and a model's properties to place (ADR 0081).
/// Open a template in it, let the user change it, then save what <see cref="ToTemplate"/> gives, or print what
/// <see cref="ToDocument"/> gives. Changes the user makes that couldn't print are refused as they're made.
/// </summary>
/// <remarks>
/// The designer draws the pages as they print, with their placeholders or filled with sample data; inserts, moves,
/// wraps, deletes and changes elements, with undo and redo; and offers a model's properties as placeholders, from a
/// model description, sample data, the application's own model, or the placeholders the template already uses.
/// </remarks>
public sealed partial class DocumentDesigner : UserControl
{
	/// <summary>How far, in device-independent pixels, the pointer moves before a press in the outline is a drag.</summary>
	private const double DragDistance = 6;

	/// <summary>The outline's item pressed on, which may be dragged.</summary>
	private OutlineNodeViewModel? pressed;

	/// <summary>Where it was pressed, on the outline.</summary>
	private Point pressedAt;

	/// <summary>Where the item being dragged would go, if it's dropped now.</summary>
	private (OutlineNodeViewModel Target, DropPosition Position)? dropAt;

	/// <summary>Whether an item is being dragged in the outline.</summary>
	private bool isDragging;

	/// <summary>Whether the outline's last press became a drag, for what a click would have chosen.</summary>
	private bool wasDragged;

	/// <summary>The model panel's property pressed on, which may be dragged onto an element.</summary>
	private ModelFieldViewModel? pressedField;

	/// <summary>Where it was pressed, on the model panel.</summary>
	private Point pressedFieldAt;

	/// <summary>Whether a property is being dragged from the model panel.</summary>
	private bool isDraggingField;

	/// <summary>The outline's item a dragged property is over, lit up, or <see langword="null"/>.</summary>
	private OutlineNodeViewModel? fieldOver;

	/// <summary>The menu opened on the chosen element, on the canvas or in the outline.</summary>
	private readonly ContextMenu elementMenu;

	/// <summary>The search for the computer's fonts, which lists them in the font properties when it's done.</summary>
	private readonly Task fontSearch;

	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentDesigner"/> class, with an empty A4 document open.
	/// </summary>
	public DocumentDesigner()
	{
		this.ViewModel = new DocumentDesignerViewModel(DocumentDesigner.EmptyDocument());
		this.ViewModel.DocumentChanged += this.OnDocumentChanged;
		this.ViewModel.MakingTable += this.OnMakingTable;
		this.ViewModel.ImagePicker = ImageFiles.PickerFor(this);
		this.ViewModel.FontPicker = FontFiles.PickerFor(this);
		this.fontSearch = this.ViewModel.FindFontsAsync(SystemFonts.FindAsync);
		this.DataContext = this.ViewModel;
		AvaloniaXamlLoader.Load(this);

		// The outline's items handle presses themselves, to be chosen, so the drag is watched before and after them
		TreeView outline = this.FindControl<TreeView>("OutlineTree")!;
		RoutingStrategies both = RoutingStrategies.Tunnel | RoutingStrategies.Bubble;
		outline.AddHandler(InputElement.PointerPressedEvent, this.OnOutlinePressed, both, handledEventsToo: true);
		outline.AddHandler(InputElement.PointerMovedEvent, this.OnOutlineMoved, both, handledEventsToo: true);
		outline.AddHandler(InputElement.PointerReleasedEvent, this.OnOutlineReleased, both, handledEventsToo: true);
		outline.AddHandler(InputElement.PointerCaptureLostEvent, this.OnOutlineCaptureLost, RoutingStrategies.Direct | RoutingStrategies.Bubble, handledEventsToo: true);

		// A property dragged from the model panel onto the outline or the canvas (ADR 0081, D9)
		TreeView model = this.FindControl<TreeView>("ModelTree")!;
		model.AddHandler(InputElement.PointerPressedEvent, this.OnFieldPressed, both, handledEventsToo: true);
		model.AddHandler(InputElement.PointerMovedEvent, this.OnFieldMoved, both, handledEventsToo: true);
		model.AddHandler(InputElement.PointerReleasedEvent, this.OnFieldReleased, both, handledEventsToo: true);
		model.AddHandler(InputElement.PointerCaptureLostEvent, this.OnFieldCaptureLost, RoutingStrategies.Direct | RoutingStrategies.Bubble, handledEventsToo: true);

		// The menu on the chosen element, from a right-click on the canvas or the outline (ADR 0081, D7 as amended)
		this.elementMenu = ElementMenu.Make(this.ViewModel);
		outline.AddHandler(InputElement.PointerPressedEvent, this.OnOutlineRightPressed, RoutingStrategies.Tunnel, handledEventsToo: true);

		// Several items chosen in the outline (ADR 0081 as amended on 2026-12-26)
		this.WireChoosing(outline);
		this.AddHandler(Control.ContextRequestedEvent, this.OnContextRequested);

		// The toolbox (ADR 0081, D7 as amended on 2026-12-18)
		this.WireToolbox(this.FindControl<ListBox>("ToolboxList")!);

		ToolbarNavigation.Attach(this.Toolbar);

		// The properties panel's editors (ADR 0081, VD-8 step 2)
		this.WireProperties(this.FindControl<ItemsControl>("PropertiesList")!);

		// Typing on the pages (ADR 0081, VD-9 step 5)
		this.WireTyping();

		// The user's own blocks (step 7)
		this.WireBlocks();
	}

	/// <summary>
	/// Raised when the document changes: when the user changes it, or another is opened.
	/// </summary>
	public event EventHandler? DocumentChanged;

	/// <summary>
	/// Gets a value indicating whether the user has changed the document since it was opened, or since
	/// <see cref="MarkSaved"/>.
	/// </summary>
	public bool IsModified
	{
		get
		{
			return this.ViewModel.IsModified;
		}
	}

	/// <summary>Gets the designer's view model, which the tests drive.</summary>
	internal DocumentDesignerViewModel ViewModel { get; }

	/// <summary>
	/// Opens a template, or a document saved as one, in place of the document open now. Its model's name and culture
	/// are kept when it's saved again.
	/// </summary>
	/// <param name="template">The template.</param>
	/// <exception cref="ArgumentNullException"><paramref name="template"/> is <see langword="null"/>.</exception>
	public void Open(DocumentTemplate template)
	{
		ArgumentNullException.ThrowIfNull(template);

		this.ViewModel.Open(DesignDocument.FromTemplate(template));
	}

	/// <summary>
	/// Gives the document as it now is, as a template to save with <see cref="DocumentTemplate.Save"/>, with the
	/// model's name and culture it was opened with.
	/// </summary>
	/// <returns>The template.</returns>
	public DocumentTemplate ToTemplate()
	{
		return this.ViewModel.Document.ToTemplate();
	}

	/// <summary>
	/// Gets or sets a value indicating whether the pages are shown filled with the sample data, or with values made
	/// up from the model, rather than with their placeholders.
	/// </summary>
	public bool IsFilled
	{
		get
		{
			return this.ViewModel.IsFilled;
		}
		set
		{
			this.ViewModel.IsFilled = value;
		}
	}

	/// <summary>
	/// Makes the document as it now is, to print or save as PDF with <see cref="Document.WritePdf"/>: filled with the
	/// sample data, or with values made up from the model, or else with each placeholder shown as itself, such as
	/// <c>{{Customer.Name}}</c>, in blue.
	/// </summary>
	/// <param name="filled">Whether it's filled.</param>
	/// <returns>The document.</returns>
	/// <exception cref="DocumentTemplateException">Filled, the sample data doesn't fit the template.</exception>
	/// <exception cref="ArgumentException">Filled, a value can't be printed where it goes.</exception>
	public Document ToDocument(bool filled)
	{
		return filled
			? FilledView.Build(this.ViewModel.Document, this.ViewModel.Model).Document
			: DesignView.Build(this.ViewModel.Document).Document;
	}

	/// <summary>
	/// Designs for an application's own model, offering its properties as placeholders and naming it in the template
	/// saved, so <see cref="DocumentTemplate.Load{TModel}(Stream, DocumentModelType{TModel})"/> checks the template
	/// against it. An application that has its model type in hand uses this; Latiprimere Designer, which can't load
	/// an application's code, opens a model description instead.
	/// </summary>
	/// <param name="model">The model's type, as a <see cref="DocumentModelContext"/> gives it.</param>
	/// <exception cref="ArgumentNullException"><paramref name="model"/> is <see langword="null"/>.</exception>
	public void UseModel(DocumentModelType model)
	{
		ArgumentNullException.ThrowIfNull(model);

		this.ViewModel.UseModelType(model);
	}

	/// <summary>
	/// Designs for the model a model description describes: an <c>.lpdm</c> file, which the source generator writes
	/// for each <see cref="DocumentModelContext"/> when a project sets <c>LatiprimereWriteDocumentModels</c>. Its
	/// properties are offered as placeholders, and the template saved names the model.
	/// </summary>
	/// <param name="stream">The file. It isn't disposed.</param>
	/// <param name="fileName">The file's name, which the model panel shows, or <see langword="null"/>.</param>
	/// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
	/// <exception cref="InvalidDataException">The file isn't a model description the designer reads; the message
	/// says why.</exception>
	public void OpenModelDescription(Stream stream, string? fileName = null)
	{
		ArgumentNullException.ThrowIfNull(stream);

		this.ViewModel.OpenModelDescription(stream, fileName);
	}

	/// <summary>
	/// Fills the template with sample data, a JSON object as <see cref="DocumentModel.FromJson"/> reads it, and shows
	/// the pages filled. Without a model description or a model, the data's shape is the model offered.
	/// </summary>
	/// <param name="stream">The JSON file. It isn't disposed.</param>
	/// <param name="fileName">The file's name, which the model panel shows, or <see langword="null"/>.</param>
	/// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
	/// <exception cref="InvalidDataException">The file isn't a JSON object, or is larger than 16 MB.</exception>
	public void OpenSampleData(Stream stream, string? fileName = null)
	{
		ArgumentNullException.ThrowIfNull(stream);

		this.ViewModel.OpenSampleData(stream, fileName);
	}

	/// <summary>
	/// Goes back to the model the template's placeholders suggest, taking away the model description, the model and
	/// the sample data, and shows the pages with their placeholders. A model otherwise stays when another template is
	/// opened.
	/// </summary>
	public void ClearModel()
	{
		this.ViewModel.ClearModel();
	}

	/// <summary>
	/// Records that the document has been saved, so <see cref="IsModified"/> is <see langword="false"/> until the user
	/// changes it again.
	/// </summary>
	public void MarkSaved()
	{
		this.ViewModel.MarkSaved();
	}

	/// <summary>
	/// Makes the document the designer starts with: an A4 page whose content is an empty column.
	/// </summary>
	/// <returns>The document.</returns>
	internal static DesignDocument EmptyDocument()
	{
		return new DesignDocument
		{
			Page = PageSettings.For(MediaSize.A4),
			Content = new Elements.PanelElement(),
		};
	}

	/// <inheritdoc/>
	protected override void OnKeyDown(KeyEventArgs e)
	{
		ArgumentNullException.ThrowIfNull(e);

		base.OnKeyDown(e);

		if (e.Key == Key.F6 && e.KeyModifiers == KeyModifiers.None && !e.Handled)
		{
			e.Handled = this.OnToolbarKey(e.Source);

			return;
		}

		// A text box or a list keeps its own keys, such as Delete and Ctrl+Z, and so does the bar over a text being typed
		// in, where Delete isn't for the whole element
		if (e.Handled || e.Source is TextBox or ComboBox || this.TypingOver.Holds(e.Source))
		{
			return;
		}

		DocumentDesignerViewModel designer = this.ViewModel;
		bool control = e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta);
		bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
		bool alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);

		// Shift+F10 opens the menu at the chosen element (ADR 0081, D12); the Menu key does when it's let go
		if (e.Key == Key.F10 && shift && !control && !alt)
		{
			e.Handled = this.OpenBlockMenu(e.Source as Visual) || this.OpenElementMenu(e.Source as Visual, null);

			return;
		}

		System.Windows.Input.ICommand? command = e.Key switch
		{
			Key.Z when control && shift                => designer.RedoCommand,
			Key.Z when control                         => designer.UndoCommand,
			Key.Y when control                         => designer.RedoCommand,
			Key.D when control                         => designer.DuplicateCommand,
			Key.C when control                         => designer.CopyCommand,
			Key.X when control                         => designer.CutCommand,
			Key.V when control                         => designer.PasteCommand,
			Key.Left when alt && shift                 => designer.InsertColumnLeftCommand,
			Key.Right when alt && shift                => designer.InsertColumnRightCommand,
			Key.Up when alt && shift                   => designer.InsertRowAboveCommand,
			Key.Down when alt && shift                 => designer.InsertRowBelowCommand,
			Key.Back when alt && shift                 => designer.DeleteColumnCommand,
			Key.Delete when alt && shift               => designer.DeleteRowCommand,
			Key.Delete                                 => designer.DeleteCommand,
			Key.M when control                         => designer.MoveToCommand,
			Key.F2 when !control && !shift && !alt     => designer.OpenChosenCommand,
			Key.A when control                         => designer.ChooseAllCommand,
			Key.OemCloseBrackets when control && shift => designer.BringToFrontCommand,
			Key.OemCloseBrackets when control          => designer.BringForwardCommand,
			Key.OemOpenBrackets when control && shift  => designer.SendToBackCommand,
			Key.OemOpenBrackets when control           => designer.SendBackwardCommand,
			Key.Up when alt                            => designer.MoveUpCommand,
			Key.Down when alt                          => designer.MoveDownCommand,
			Key.Escape when !control && !shift && !alt => designer.ChooseParentCommand,
			_                                          => null
		};

		if (command is not null)
		{
			bool can = command.CanExecute(null);

			if (can)
			{
				command.Execute(null);
			}

			// Esc with nothing around what's chosen is left to whatever else uses it, such as the window
			e.Handled = can || e.Key != Key.Escape;
		}
	}

	/// <summary>
	/// Finds the outline's item a visual is part of.
	/// </summary>
	/// <param name="visual">The visual, such as the text under the pointer.</param>
	/// <returns>The item's border, which shows where a drop would go, with the item, or <see langword="null"/>.</returns>
	private static (Border Border, OutlineNodeViewModel Node)? ItemOf(Visual? visual)
	{
		Border? border = visual as Border is { } own && own.Classes.Contains("outlineItem") ? own : null;
		border ??= visual?.GetVisualAncestors().OfType<Border>().FirstOrDefault(found => found.Classes.Contains("outlineItem"));

		if (border is null)
		{
			// Beside an item's text, the pointer is over its row, not its border
			TreeViewItem? row = visual as TreeViewItem ?? visual?.FindAncestorOfType<TreeViewItem>();
			border = row?.GetVisualDescendants().OfType<Border>().FirstOrDefault(found => found.Classes.Contains("outlineItem"));
		}

		return border is { DataContext: OutlineNodeViewModel node } ? (border, node) : null;
	}

	/// <summary>Gets the menu opened on the chosen element, which the tests open.</summary>
	internal ContextMenu ElementMenuForTests
	{
		get
		{
			return this.elementMenu;
		}
	}

	/// <summary>
	/// Chooses the outline's item right-clicked, for the menu opened when it's let go.
	/// </summary>
	/// <param name="sender">The outline.</param>
	/// <param name="e">The press.</param>
	private void OnOutlineRightPressed(object? sender, PointerPressedEventArgs e)
	{
		if (sender is TreeView outline && e.GetCurrentPoint(outline).Properties.IsRightButtonPressed && DocumentDesigner.ItemOf(e.Source as Visual) is (_, OutlineNodeViewModel node))
		{
			// On one of several chosen, the menu is for them all, so the outline mustn't choose it alone
			if (this.IsOneOfSeveral(node))
			{
				e.Handled = true;
			}
			else
			{
				this.ViewModel.SelectedNode = node;
			}
		}
	}

	/// <summary>
	/// Opens the menu on the chosen element when the canvas or the outline asks for a context menu.
	/// </summary>
	/// <param name="sender">The designer.</param>
	/// <param name="e">The request, with where the pointer is when it came from one.</param>
	private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
	{
		if (e.Handled)
		{
			return;
		}

		Visual? source = e.Source as Visual;

		if (this.OpenBlockMenu(source))
		{
			e.Handled = true;

			return;
		}

		Control? over = DocumentDesigner.MenuOwner(source);
		e.Handled = over is not null && this.OpenElementMenu(source, e.TryGetPosition(over, out Point point) ? point : null);
	}

	/// <summary>
	/// Opens the menu on the chosen element: at the pointer, or, from the keyboard, beside the chosen element on the
	/// canvas or its item in the outline.
	/// </summary>
	/// <param name="source">What the request came from, which must be the canvas or the outline.</param>
	/// <param name="pointer">Where the pointer is, on that, or <see langword="null"/> from the keyboard.</param>
	/// <returns>Whether it was opened.</returns>
	private bool OpenElementMenu(Visual? source, Point? pointer)
	{
		Control? owner = DocumentDesigner.MenuOwner(source);

		if (owner is null)
		{
			return false;
		}

		Control target = owner;
		Rect? place = null;
		this.isMenuAtPointer = pointer is not null;

		if (pointer is Point at)
		{
			place = new Rect(at, new Size(1, 1));
		}
		else if (owner is PageCanvas canvas)
		{
			place = canvas.SelectedPlace();
		}
		else if (owner is TreeView outline && this.ViewModel.SelectedNode is OutlineNodeViewModel chosen && outline.TreeContainerFromItem(chosen) is Control row)
		{
			target = row;
		}

		this.elementMenu.Placement = PlacementMode.BottomEdgeAlignedLeft;
		this.elementMenu.PlacementRect = place;
		this.elementMenu.Open(target);

		return true;
	}

	/// <summary>
	/// Finds the canvas or the outline a visual is part of, which have the menu.
	/// </summary>
	/// <param name="visual">The visual.</param>
	/// <returns>The canvas or the outline, or <see langword="null"/>.</returns>
	private static Control? MenuOwner(Visual? visual)
	{
		for (Visual? at = visual; at is not null; at = at.GetVisualParent())
		{
			if (at is PageCanvas canvas)
			{
				return canvas;
			}

			if (at is TreeView { Name: "OutlineTree" } outline)
			{
				return outline;
			}
		}

		return null;
	}

	/// <summary>
	/// Notes the outline's item pressed on, which may be dragged.
	/// </summary>
	/// <param name="sender">The outline.</param>
	/// <param name="e">The press.</param>
	private void OnOutlinePressed(object? sender, PointerPressedEventArgs e)
	{
		if (sender is not TreeView outline || !e.GetCurrentPoint(outline).Properties.IsLeftButtonPressed)
		{
			return;
		}

		this.pressed = DocumentDesigner.ItemOf(e.Source as Visual)?.Node;
		this.pressedAt = e.GetPosition(outline);
		this.isDragging = false;
		this.wasDragged = false;
	}

	/// <summary>
	/// Drags an item once the pointer has moved far enough, showing where it would go.
	/// </summary>
	/// <param name="sender">The outline.</param>
	/// <param name="e">The move.</param>
	private void OnOutlineMoved(object? sender, PointerEventArgs e)
	{
		if (sender is not TreeView outline || this.pressed is not OutlineNodeViewModel dragged)
		{
			return;
		}

		Point at = e.GetPosition(outline);

		if (!this.isDragging)
		{
			if (Math.Abs(at.X - this.pressedAt.X) < DocumentDesigner.DragDistance && Math.Abs(at.Y - this.pressedAt.Y) < DocumentDesigner.DragDistance)
			{
				return;
			}

			this.isDragging = true;
			this.wasDragged = true;
			e.Pointer.Capture(outline);
		}

		this.ViewModel.Outline[0].ClearDrop();
		this.dropAt = null;

		if (DocumentDesigner.ItemOf(outline.InputHitTest(at) as Visual) is not (Border border, OutlineNodeViewModel target))
		{
			return;
		}

		// The top quarter is before the item, the bottom quarter after, and the middle into it, where it can go
		double y = e.GetPosition(border).Y / Math.Max(1, border.Bounds.Height);

		DropPosition[] tries = y < 0.25 ? [DropPosition.Before]
			: y > 0.75 ? [DropPosition.After]
			: [DropPosition.Into, y < 0.5 ? DropPosition.Before : DropPosition.After];

		foreach (DropPosition position in tries)
		{
			if (this.ViewModel.DropPlace(dragged, target, position) is not null)
			{
				this.dropAt = (target, position);
				target.IsDropBefore = position == DropPosition.Before;
				target.IsDropInto = position == DropPosition.Into;
				target.IsDropAfter = position == DropPosition.After;

				break;
			}
		}

		e.Handled = true;
	}

	/// <summary>
	/// Drops a dragged item where it would go.
	/// </summary>
	/// <param name="sender">The outline.</param>
	/// <param name="e">The release.</param>
	private void OnOutlineReleased(object? sender, PointerReleasedEventArgs e)
	{
		OutlineNodeViewModel? dragged = this.pressed;
		(OutlineNodeViewModel Target, DropPosition Position)? drop = this.isDragging ? this.dropAt : null;
		bool wasDragging = this.isDragging;
		this.EndOutlineDrag();

		// Only a drag took the pointer; letting it go after a click would take the click from an item's arrow
		if (wasDragging)
		{
			e.Pointer.Capture(null);
		}

		if (dragged is not null && drop is (OutlineNodeViewModel target, DropPosition position))
		{
			this.ViewModel.Drop(dragged, target, position, DocumentDesigner.IsCopying(e.KeyModifiers));
			e.Handled = true;
		}
	}

	/// <summary>
	/// Gets a value indicating whether a drag copies rather than moves: with Ctrl, or Cmd on macOS.
	/// </summary>
	/// <param name="modifiers">The keys held.</param>
	/// <returns>Whether it copies.</returns>
	internal static bool IsCopying(KeyModifiers modifiers)
	{
		return modifiers.HasFlag(KeyModifiers.Control) || modifiers.HasFlag(KeyModifiers.Meta);
	}

	/// <summary>
	/// Stops a drag that lost the pointer, as when the window loses focus.
	/// </summary>
	/// <param name="sender">The outline.</param>
	/// <param name="e">Nothing.</param>
	private void OnOutlineCaptureLost(object? sender, PointerCaptureLostEventArgs e)
	{
		if (this.isDragging)
		{
			this.EndOutlineDrag();
		}
	}

	/// <summary>
	/// Forgets the drag, and clears where it would have gone.
	/// </summary>
	private void EndOutlineDrag()
	{
		this.pressed = null;
		this.isDragging = false;
		this.dropAt = null;
		this.ViewModel.Outline[0].ClearDrop();
	}

	/// <summary>
	/// Notes the model panel's property pressed on, which may be dragged.
	/// </summary>
	/// <param name="sender">The model panel's tree.</param>
	/// <param name="e">The press.</param>
	private void OnFieldPressed(object? sender, PointerPressedEventArgs e)
	{
		if (sender is not Visual tree || !e.GetCurrentPoint(tree).Properties.IsLeftButtonPressed)
		{
			return;
		}

		Visual? source = e.Source as Visual;
		this.pressedField = (source as StyledElement ?? source?.FindAncestorOfType<TreeViewItem>())?.DataContext as ModelFieldViewModel;
		this.pressedFieldAt = e.GetPosition(tree);
		this.isDraggingField = false;
	}

	/// <summary>
	/// Drags a property once the pointer has moved far enough, lighting up the outline's item or the element on the
	/// canvas it would go into.
	/// </summary>
	/// <param name="sender">The model panel's tree.</param>
	/// <param name="e">The move.</param>
	private void OnFieldMoved(object? sender, PointerEventArgs e)
	{
		if (sender is not InputElement tree || this.pressedField is null)
		{
			return;
		}

		Point at = e.GetPosition(tree);

		if (!this.isDraggingField)
		{
			if (Math.Abs(at.X - this.pressedFieldAt.X) < DocumentDesigner.DragDistance && Math.Abs(at.Y - this.pressedFieldAt.Y) < DocumentDesigner.DragDistance)
			{
				return;
			}

			this.isDraggingField = true;
			e.Pointer.Capture(tree);
		}

		this.ClearFieldOver();

		switch (this.FieldTarget(e, this.pressedField.Field))
		{
			case (OutlineNodeViewModel node, null, null):
				node.IsDropInto = true;
				this.fieldOver = node;
				break;

			case (null, ElementPath path, null):
				this.ViewModel.Canvas.Hovered = path;
				break;

			case (null, null, CanvasDropTarget place):
				this.ViewModel.Canvas.PendingFromKeyboard = false;
				this.ViewModel.Canvas.Pending = place;
				break;
		}

		e.Handled = true;
	}

	/// <summary>
	/// Puts a dragged property into what it's dropped on.
	/// </summary>
	/// <param name="sender">The model panel's tree.</param>
	/// <param name="e">The release.</param>
	private void OnFieldReleased(object? sender, PointerReleasedEventArgs e)
	{
		ModelFieldViewModel? field = this.pressedField;
		bool dropped = this.isDraggingField;
		(OutlineNodeViewModel? Node, ElementPath? Path, CanvasDropTarget? Place) target = dropped && field is not null ? this.FieldTarget(e, field.Field) : (null, null, null);
		this.EndFieldDrag();

		// Only a drag took the pointer; letting it go after a click would take the click from an item's arrow
		if (dropped)
		{
			e.Pointer.Capture(null);
		}

		if (field is null || !dropped)
		{
			return;
		}

		switch (target)
		{
			case (OutlineNodeViewModel node, null, null):
				this.ViewModel.UseField(field.Field, node.Target);
				break;

			case (null, null, CanvasDropTarget place):
				this.ViewModel.PlaceField(field.Field, place, snap: !e.KeyModifiers.HasFlag(KeyModifiers.Alt));
				break;

			case (null, ElementPath path, null):
				this.isFieldDropped = true;
				this.ViewModel.UseFieldAt(field.Field, path);
				this.isFieldDropped = false;
				break;
		}

		e.Handled = true;
	}

	/// <summary>
	/// Stops a property's drag that lost the pointer.
	/// </summary>
	/// <param name="sender">The model panel's tree.</param>
	/// <param name="e">Nothing.</param>
	private void OnFieldCaptureLost(object? sender, PointerCaptureLostEventArgs e)
	{
		if (this.isDraggingField)
		{
			this.EndFieldDrag();
		}
	}

	/// <summary>
	/// Finds what a dragged property is over: an outline's item, an element on the canvas that takes it, or a place
	/// there for an element of its own.
	/// </summary>
	/// <param name="e">The pointer's event.</param>
	/// <param name="field">The property.</param>
	/// <returns>The item, the element's path or the place, or none of them.</returns>
	private (OutlineNodeViewModel? Node, ElementPath? Path, CanvasDropTarget? Place) FieldTarget(PointerEventArgs e, ModelField field)
	{
		Visual? over = this.InputHitTest(e.GetPosition(this)) as Visual;

		if (DocumentDesigner.ItemOf(over) is (_, OutlineNodeViewModel node) && node.Target.Kind != OutlineTargetKind.Document)
		{
			return (node, null, null);
		}

		if ((over as PageCanvas ?? over?.FindAncestorOfType<PageCanvas>()) is not PageCanvas canvas)
		{
			return (null, null, null);
		}

		Point at = e.GetPosition(canvas);
		ElementPath? path = canvas.Locate(at) is (int page, double x, double y) ? this.ViewModel.Canvas.ElementAt(page, x, y) : null;
		canvas.ScrollNear(at);

		// A value or an image that nothing under the pointer takes is an element of its own, where a new one would go
		if (ModelUse.Makes(field) is NewElementKind kind && (path is null || !ModelUse.GoesInto(this.ViewModel.Document.Get(path), field)))
		{
			return (null, null, canvas.NewDropAt(this.ViewModel.Canvas, kind, at));
		}

		return (null, path, null);
	}

	/// <summary>
	/// Clears the outline's item and the canvas's element a dragged property was over.
	/// </summary>
	private void ClearFieldOver()
	{
		if (this.fieldOver is not null)
		{
			this.fieldOver.IsDropInto = false;
			this.fieldOver = null;
		}

		this.ViewModel.Canvas.Hovered = null;

		if (!this.ViewModel.Canvas.PendingFromKeyboard)
		{
			this.ViewModel.Canvas.Pending = null;
		}
	}

	/// <summary>
	/// Forgets the property's drag.
	/// </summary>
	private void EndFieldDrag()
	{
		this.ClearFieldOver();
		this.pressedField = null;
		this.isDraggingField = false;
	}

	/// <summary>
	/// Passes the view model's notice of a change on to the control's users.
	/// </summary>
	/// <param name="sender">The view model.</param>
	/// <param name="e">Nothing.</param>
	private void OnDocumentChanged(object? sender, EventArgs e)
	{
		this.DocumentChanged?.Invoke(this, EventArgs.Empty);
	}
}
