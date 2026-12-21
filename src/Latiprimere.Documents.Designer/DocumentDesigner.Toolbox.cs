using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.ViewModels;

namespace Latiprimere.Documents.Designer;

/// <summary>
/// The toolbox's keys and pointer (ADR 0081, D7 as amended on 2026-12-18, and D12): one tab stop, the arrow keys,
/// Home and End to move between tiles, a letter to go to the next tile it starts, Enter or a double-click to insert,
/// and a tile's tooltip shown when the keyboard reaches it, as when the pointer does.
/// </summary>
public sealed partial class DocumentDesigner
{
	/// <summary>The tile whose tooltip the keyboard opened, closed when the keyboard leaves it.</summary>
	private ListBoxItem? tipShown;

	/// <summary>The tile pressed on, which may be dragged, or picked up by a click, or <see langword="null"/>.</summary>
	private ToolboxTileViewModel? pressedTile;

	/// <summary>Where it was pressed, on the designer.</summary>
	private Point pressedTileAt;

	/// <summary>Whether the press was the first of a click, rather than the second of a double-click.</summary>
	private bool pressedTileOnce;

	/// <summary>Whether a tile is being dragged.</summary>
	private bool isDraggingTile;

	/// <summary>The outline's item and position a dragged tile would go to, or <see langword="null"/>.</summary>
	private (OutlineNodeViewModel Node, DropPosition Position)? tileOutlineDrop;

	/// <summary>Where on the pages a dragged tile would go, or <see langword="null"/>.</summary>
	private CanvasDropTarget? tileCanvasDrop;

	/// <summary>
	/// Gets or sets a value indicating whether the toolbox shows its tiles as icons only, with no names, to leave more
	/// room for the pages. An app may remember it between sessions, as Latiprimere Designer does.
	/// </summary>
	public bool IsToolboxCompact
	{
		get
		{
			return this.ViewModel.Toolbox.IsCompact;
		}

		set
		{
			this.ViewModel.Toolbox.IsCompact = value;
		}
	}

	/// <summary>Gets the toolbox's list of tiles, which the tests drive.</summary>
	internal ListBox ToolboxListForTests
	{
		get
		{
			return this.FindControl<ListBox>("ToolboxList")!;
		}
	}

	/// <summary>
	/// Watches the toolbox's keys, double-clicks and focus.
	/// </summary>
	/// <param name="list">The toolbox's list of tiles.</param>
	private void WireToolbox(ListBox list)
	{
		// A tile is dragged onto the pages or the outline, or clicked to pick it up (ADR 0081, D7 as amended)
		RoutingStrategies both = RoutingStrategies.Tunnel | RoutingStrategies.Bubble;
		list.AddHandler(InputElement.PointerPressedEvent, this.OnTilePressed, both, handledEventsToo: true);
		list.AddHandler(InputElement.PointerMovedEvent, this.OnTileMoved, both, handledEventsToo: true);
		list.AddHandler(InputElement.PointerReleasedEvent, this.OnTileReleased, both, handledEventsToo: true);
		list.AddHandler(InputElement.PointerCaptureLostEvent, this.OnTileCaptureLost, RoutingStrategies.Direct | RoutingStrategies.Bubble, handledEventsToo: true);

		// While the keyboard places an element, its keys are the placing's wherever the focus is
		this.AddHandler(InputElement.KeyDownEvent, this.OnPlacingKeyDown, RoutingStrategies.Tunnel);

		// The new element's main property takes the focus once its editors are made, after the binding has run
		this.ViewModel.NewElementPlaced += (sender, e) => Dispatcher.UIThread.Post(this.FocusMainProperty, DispatcherPriority.Loaded);
		this.ViewModel.PropertyRestructured += (sender, property) => Dispatcher.UIThread.Post(() => this.FocusProperty(property.Group, property.Name), DispatcherPriority.Loaded);

		list.AddHandler(InputElement.KeyDownEvent, this.OnToolboxKeyDown, RoutingStrategies.Tunnel);
		list.AddHandler(InputElement.TextInputEvent, this.OnToolboxTextInput, RoutingStrategies.Tunnel);
		list.AddHandler(InputElement.DoubleTappedEvent, this.OnToolboxDoubleTapped);
		list.AddHandler(InputElement.GotFocusEvent, this.OnToolboxGotFocus);
		list.AddHandler(InputElement.LostFocusEvent, this.OnToolboxLostFocus);
	}

	/// <summary>
	/// Inserts the chosen tile's element on Enter, and goes to the first or the last tile on Home and End.
	/// </summary>
	/// <param name="sender">The list.</param>
	/// <param name="e">The key.</param>
	private void OnToolboxKeyDown(object? sender, KeyEventArgs e)
	{
		ToolboxViewModel toolbox = this.ViewModel.Toolbox;

		// Ctrl+Enter, or Cmd+Enter, chooses where the tile's element goes with the arrow keys
		if (e.Key == Key.Enter && DocumentDesigner.IsCopying(e.KeyModifiers) && toolbox.SelectedTile is ToolboxTileViewModel placed)
		{
			this.CloseTip();
			this.ViewModel.StartPlacing(placed.Kind);
			e.Handled = true;

			return;
		}

		if (sender is not ListBox list || e.KeyModifiers != KeyModifiers.None)
		{
			return;
		}

		switch (e.Key)
		{
			case Key.Enter when toolbox.SelectedTile is not null:
				this.InsertFromToolbox(toolbox.SelectedTile);
				e.Handled = true;
				break;

			case Key.Home when toolbox.Tiles.Count > 0:
				this.GoToTile(list, toolbox.Tiles[0]);
				e.Handled = true;
				break;

			case Key.End when toolbox.Tiles.Count > 0:
				this.GoToTile(list, toolbox.Tiles[^1]);
				e.Handled = true;
				break;
		}
	}

	/// <summary>
	/// Goes to the next tile whose name starts with the letter typed.
	/// </summary>
	/// <param name="sender">The list.</param>
	/// <param name="e">The text typed.</param>
	private void OnToolboxTextInput(object? sender, TextInputEventArgs e)
	{
		if (sender is not ListBox list || e.Text is not { Length: 1 } text || !char.IsLetterOrDigit(text[0]))
		{
			return;
		}

		if (this.ViewModel.Toolbox.NextStartingWith(text[0]) is ToolboxTileViewModel tile)
		{
			this.GoToTile(list, tile);
		}

		e.Handled = true;
	}

	/// <summary>
	/// Inserts the element of the tile double-clicked.
	/// </summary>
	/// <param name="sender">The list.</param>
	/// <param name="e">The double-click.</param>
	private void OnToolboxDoubleTapped(object? sender, TappedEventArgs e)
	{
		if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext is ToolboxTileViewModel tile)
		{
			this.InsertFromToolbox(tile);
			e.Handled = true;
		}
	}

	/// <summary>
	/// Chooses the first tile when the keyboard reaches the toolbox with none chosen, and shows the tooltip of the
	/// tile the keyboard reaches.
	/// </summary>
	/// <param name="sender">The list.</param>
	/// <param name="e">The focus.</param>
	private void OnToolboxGotFocus(object? sender, FocusChangedEventArgs e)
	{
		if (sender is not ListBox list || e.NavigationMethod == NavigationMethod.Pointer)
		{
			return;
		}

		ToolboxViewModel toolbox = this.ViewModel.Toolbox;

		if (toolbox.SelectedTile is null && toolbox.Tiles.Count > 0)
		{
			this.GoToTile(list, toolbox.Tiles[0]);

			return;
		}

		if (e.Source is ListBoxItem item)
		{
			this.ShowTip(item);
		}
	}

	/// <summary>
	/// Closes the tooltip the keyboard opened, when the focus leaves its tile.
	/// </summary>
	/// <param name="sender">The list.</param>
	/// <param name="e">The focus.</param>
	private void OnToolboxLostFocus(object? sender, RoutedEventArgs e)
	{
		if (this.tipShown is ListBoxItem item && !item.IsKeyboardFocusWithin)
		{
			ToolTip.SetIsOpen(item, false);
			this.tipShown = null;
		}
	}

	/// <summary>
	/// Chooses a tile and moves the keyboard's focus to it, scrolled into view, showing its tooltip.
	/// </summary>
	/// <param name="list">The list.</param>
	/// <param name="tile">The tile.</param>
	private void GoToTile(ListBox list, ToolboxTileViewModel tile)
	{
		this.ViewModel.Toolbox.SelectedTile = tile;
		list.ScrollIntoView(tile);

		if (list.ContainerFromItem(tile) is ListBoxItem item)
		{
			item.Focus(NavigationMethod.Directional);
			this.ShowTip(item);
		}
	}

	/// <summary>
	/// Shows a tile's tooltip, closing the one shown before.
	/// </summary>
	/// <param name="item">The tile's item.</param>
	private void ShowTip(ListBoxItem item)
	{
		if (this.tipShown is ListBoxItem shown && !ReferenceEquals(shown, item))
		{
			ToolTip.SetIsOpen(shown, false);
		}

		this.tipShown = item;
		ToolTip.SetIsOpen(item, true);
	}

	/// <summary>
	/// Inserts a tile's element, then puts the focus on its main property in the properties panel, its text or a
	/// barcode's data, so it can be typed at once.
	/// </summary>
	/// <param name="tile">The tile.</param>
	private void InsertFromToolbox(ToolboxTileViewModel tile)
	{
		this.CloseTip();
		this.ViewModel.Toolbox.InsertTile(tile);
	}

	/// <summary>
	/// Closes the tooltip the keyboard opened, if it's open.
	/// </summary>
	private void CloseTip()
	{
		if (this.tipShown is ListBoxItem shown)
		{
			ToolTip.SetIsOpen(shown, false);
			this.tipShown = null;
		}
	}

	/// <summary>
	/// Takes the keys of the keyboard's placing: the arrow keys, Home and End step through the places, Enter puts the
	/// element there and Esc stops. Esc also puts down a tile picked up, and stops a tile's drag.
	/// </summary>
	/// <param name="sender">The designer.</param>
	/// <param name="e">The key.</param>
	private void OnPlacingKeyDown(object? sender, KeyEventArgs e)
	{
		DocumentDesignerViewModel designer = this.ViewModel;

		if (!designer.IsPlacing)
		{
			if (e.Key == Key.Escape && this.isDraggingTile)
			{
				this.EndTileDrag(null);
				e.Handled = true;
			}
			else if (e.Key == Key.Escape && designer.Held is not null)
			{
				designer.PutDown();
				e.Handled = true;
			}

			return;
		}

		switch (e.Key)
		{
			case Key.Up or Key.Left:
				designer.StepPlacing(-1);
				break;

			case Key.Down or Key.Right:
				designer.StepPlacing(1);
				break;

			case Key.Home:
				designer.StepPlacingTo(last: false);
				break;

			case Key.End:
				designer.StepPlacingTo(last: true);
				break;

			case Key.Enter:
				designer.FinishPlacing();
				break;

			case Key.Escape or Key.Tab:
				designer.CancelPlacing();
				break;

			default:
				return;
		}

		e.Handled = true;
	}

	/// <summary>
	/// Notes the tile pressed on, which may be dragged, or picked up when it's let go.
	/// </summary>
	/// <param name="sender">The toolbox's list.</param>
	/// <param name="e">The press.</param>
	private void OnTilePressed(object? sender, PointerPressedEventArgs e)
	{
		if (sender is not Visual list || !e.GetCurrentPoint(list).Properties.IsLeftButtonPressed)
		{
			return;
		}

		this.pressedTile = DocumentDesigner.TileOf(e.Source as Visual);
		this.pressedTileAt = e.GetPosition(this);
		this.pressedTileOnce = e.ClickCount < 2;
		this.isDraggingTile = false;
	}

	/// <summary>
	/// Drags a tile once the pointer has moved far enough, showing where its element would go: on the pages, as their
	/// drop line, or in the outline, as its items' drops.
	/// </summary>
	/// <param name="sender">The toolbox's list.</param>
	/// <param name="e">The move.</param>
	private void OnTileMoved(object? sender, PointerEventArgs e)
	{
		if (sender is not InputElement list || this.pressedTile is not ToolboxTileViewModel tile)
		{
			return;
		}

		Point at = e.GetPosition(this);

		if (!this.isDraggingTile)
		{
			if (Math.Abs(at.X - this.pressedTileAt.X) < DocumentDesigner.DragDistance && Math.Abs(at.Y - this.pressedTileAt.Y) < DocumentDesigner.DragDistance)
			{
				return;
			}

			this.isDraggingTile = true;
			this.CloseTip();
			this.ViewModel.PutDown();
			e.Pointer.Capture(list);
		}

		this.FindTileDrop(tile.Kind, e);
		list.Cursor = new Cursor(this.tileOutlineDrop is not null || this.tileCanvasDrop is not null ? StandardCursorType.DragCopy : StandardCursorType.No);
		e.Handled = true;
	}

	/// <summary>
	/// Puts a dragged tile's element where it would go, or picks up a tile clicked.
	/// </summary>
	/// <param name="sender">The toolbox's list.</param>
	/// <param name="e">The release.</param>
	private void OnTileReleased(object? sender, PointerReleasedEventArgs e)
	{
		if (this.pressedTile is not ToolboxTileViewModel tile)
		{
			return;
		}

		if (!this.isDraggingTile)
		{
			// The second click of a double-click inserts instead
			if (this.pressedTileOnce)
			{
				this.ViewModel.PickUp(tile);
			}

			this.pressedTile = null;

			return;
		}

		this.FindTileDrop(tile.Kind, e);
		(OutlineNodeViewModel Node, DropPosition Position)? outlineDrop = this.tileOutlineDrop;
		CanvasDropTarget? canvasDrop = this.tileCanvasDrop;
		this.EndTileDrag(e.Pointer);

		if (outlineDrop is (OutlineNodeViewModel node, DropPosition position))
		{
			this.ViewModel.PlaceNewOnOutline(tile.Kind, node, position);
		}
		else if (canvasDrop is CanvasDropTarget target)
		{
			this.ViewModel.Canvas.PlaceNew(tile.Kind, target, snap: !e.KeyModifiers.HasFlag(KeyModifiers.Alt));
		}

		e.Handled = true;
	}

	/// <summary>
	/// Stops a tile's drag that lost the pointer, as when the window loses focus.
	/// </summary>
	/// <param name="sender">The toolbox's list.</param>
	/// <param name="e">Nothing.</param>
	private void OnTileCaptureLost(object? sender, PointerCaptureLostEventArgs e)
	{
		if (this.isDraggingTile)
		{
			this.EndTileDrag(null);
		}
	}

	/// <summary>
	/// Finds where a dragged tile's element would go: an outline's item, before, into or after it as the outline's own
	/// drag does, or a place on the pages. The status line says where, or why it can't go there.
	/// </summary>
	/// <param name="kind">The kind of element.</param>
	/// <param name="e">The pointer's event.</param>
	private void FindTileDrop(NewElementKind kind, PointerEventArgs e)
	{
		this.ClearTileDrop();
		Visual? over = this.InputHitTest(e.GetPosition(this)) as Visual;

		if (DocumentDesigner.ItemOf(over) is (Border border, OutlineNodeViewModel node))
		{
			double y = e.GetPosition(border).Y / Math.Max(1, border.Bounds.Height);

			DropPosition[] tries = y < 0.25 ? [DropPosition.Before]
				: y > 0.75 ? [DropPosition.After]
				: [DropPosition.Into, y < 0.5 ? DropPosition.Before : DropPosition.After];

			string? why = null;

			foreach (DropPosition position in tries)
			{
				(bool can, string? words) = this.ViewModel.NewDropOnOutline(kind, node, position);

				if (can)
				{
					this.tileOutlineDrop = (node, position);
					node.IsDropBefore = position == DropPosition.Before;
					node.IsDropInto = position == DropPosition.Into;
					node.IsDropAfter = position == DropPosition.After;
					this.ViewModel.Canvas.Status = words;

					return;
				}

				why ??= words;
			}

			this.ViewModel.Canvas.Status = why ?? this.ViewModel.Canvas.Status;

			return;
		}

		if ((over as PageCanvas ?? over?.FindAncestorOfType<PageCanvas>()) is PageCanvas canvas)
		{
			Point point = e.GetPosition(canvas);
			this.tileCanvasDrop = canvas.NewDropAt(this.ViewModel.Canvas, kind, point);
			this.ViewModel.Canvas.PendingFromKeyboard = false;
			this.ViewModel.Canvas.Pending = this.tileCanvasDrop;
			canvas.ScrollNear(point);
		}
	}

	/// <summary>
	/// Clears where a dragged tile's element would have gone.
	/// </summary>
	private void ClearTileDrop()
	{
		this.tileOutlineDrop = null;
		this.tileCanvasDrop = null;
		this.ViewModel.Outline[0].ClearDrop();

		if (!this.ViewModel.Canvas.PendingFromKeyboard)
		{
			this.ViewModel.Canvas.Pending = null;
		}
	}

	/// <summary>
	/// Forgets a tile's drag, clears where it would have gone, and lets the pointer go.
	/// </summary>
	/// <param name="pointer">The pointer, or <see langword="null"/> when it's already gone.</param>
	private void EndTileDrag(IPointer? pointer)
	{
		bool dragged = this.isDraggingTile;
		this.pressedTile = null;
		this.isDraggingTile = false;
		this.ClearTileDrop();
		this.ToolboxListForTests.Cursor = Cursor.Default;
		pointer?.Capture(null);

		if (dragged && pointer is null)
		{
			this.ViewModel.Canvas.Status = null;
		}
	}

	/// <summary>
	/// Finds the toolbox's tile a visual is part of.
	/// </summary>
	/// <param name="visual">The visual, such as the icon under the pointer.</param>
	/// <returns>The tile, or <see langword="null"/>.</returns>
	private static ToolboxTileViewModel? TileOf(Visual? visual)
	{
		return visual?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext as ToolboxTileViewModel;
	}

	/// <summary>
	/// Puts focus on a property's editor in the panel, as after the panel was shown afresh by changing it.
	/// </summary>
	/// <param name="group">The property's heading.</param>
	/// <param name="name">Its name.</param>
	internal void FocusProperty(string group, string name)
	{
		ItemsControl properties = this.FindControl<ItemsControl>("PropertiesList")!;

		Control? editor = properties.GetVisualDescendants()
			.OfType<Control>()
			.FirstOrDefault(control => control.Focusable && control.IsEffectivelyVisible && control.DataContext is PropertyEditorViewModel { Property: DesignProperty found } && found.Group == group && found.Name == name);

		editor?.Focus(NavigationMethod.Tab);
	}

	/// <summary>
	/// Puts the focus on the chosen element's main property, as an image's <b>Choose image…</b>, or else on its first
	/// that can be typed in, with its text selected.
	/// </summary>
	internal void FocusMainProperty()
	{
		ItemsControl properties = this.FindControl<ItemsControl>("PropertiesList")!;

		// A property marked to come first, as an image's Choose image…, or else the first that can be typed in
		Control? main = properties.GetVisualDescendants()
			.OfType<Control>()
			.FirstOrDefault(control => control.Focusable && control.IsEffectivelyVisible && control.IsEffectivelyEnabled && control.DataContext is PropertyEditorViewModel { IsMain: true });

		if (main is not null)
		{
			main.Focus(NavigationMethod.Tab);

			return;
		}

		TextBox? first = properties.GetVisualDescendants()
			.OfType<TextBox>()
			.FirstOrDefault(box => box.IsEffectivelyVisible && box.IsEffectivelyEnabled && !box.IsReadOnly);

		if (first is not null)
		{
			first.Focus(NavigationMethod.Tab);
			first.SelectAll();
		}
	}
}
