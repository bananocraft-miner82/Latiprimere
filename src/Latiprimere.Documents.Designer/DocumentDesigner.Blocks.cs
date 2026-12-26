using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.ViewModels;

namespace Latiprimere.Documents.Designer;

/// <summary>
/// The user's own blocks (ADR 0081 as amended on 2026-12-26, step 7): the application gives them and keeps them, and the
/// user saves what's chosen as one, and renames and deletes them in the toolbox.
/// </summary>
public sealed partial class DocumentDesigner
{
	/// <summary>Whether the element's menu was last opened by the pointer, so what it asks is asked there.</summary>
	private bool isMenuAtPointer;

	/// <summary>
	/// Raised when the user saves, renames, replaces or deletes a block, for the application to keep the change.
	/// <see cref="SavedBlocks"/> has it already. Setting that doesn't raise this.
	/// </summary>
	public event EventHandler<SavedBlocksChangedEventArgs>? SavedBlocksChanged;

	/// <summary>
	/// Gets or sets the blocks in the toolbox under <b>Your blocks</b>, or <see langword="null"/>, as it is at first, to
	/// offer none, and no saving of them. The application gives those it keeps, or an empty list when there are none yet,
	/// and keeps what the user changes when <see cref="SavedBlocksChanged"/> is raised. The list is copied, so later
	/// changes to it aren't seen.
	/// </summary>
	/// <exception cref="ArgumentException">A block is <see langword="null"/>, or two have the same name, whatever its
	/// case.</exception>
	public IReadOnlyList<SavedBlock>? SavedBlocks
	{
		get
		{
			return this.ViewModel.SavedBlocks;
		}

		set
		{
			this.ViewModel.UseSavedBlocks(value);
		}
	}

	/// <summary>Gets the menu last opened on a block's tile, which the tests use, or <see langword="null"/>.</summary>
	internal ContextMenu? BlockMenuForTests { get; private set; }

	/// <summary>
	/// Passes the blocks' changes on, and shows what's asked about them.
	/// </summary>
	private void WireBlocks()
	{
		this.ViewModel.SavedBlocksChanged += (sender, e) => this.SavedBlocksChanged?.Invoke(this, e);
		this.ViewModel.SavedBlockPlaced += (sender, e) => Dispatcher.UIThread.Post(() => this.FindControl<Control>("Pages")!.Focus(), DispatcherPriority.Loaded);

		// Once the menu it was asked from has closed, as that would close it too
		this.ViewModel.AskingAboutBlock += (sender, e) => Dispatcher.UIThread.Post(this.ShowBlockPrompt);
	}

	/// <summary>
	/// Shows what's asked about a block: beside its tile, or for a new one, at the pointer or beside what's chosen.
	/// </summary>
	private void ShowBlockPrompt()
	{
		ListBox list = this.ToolboxListForTests;

		if (this.ViewModel.BlockPrompt is not BlockPromptViewModel prompt || FlyoutBase.GetAttachedFlyout(list) is not Flyout flyout)
		{
			return;
		}

		// The menu it was asked from gave its tile the focus back, with its tooltip
		this.CloseTip();
		Control target = list;
		Point? beside = null;

		if (prompt.Tile is ToolboxTileViewModel tile)
		{
			if (list.ContainerFromItem(tile) is Control item)
			{
				ToolTip.SetIsOpen(item, false);
				beside = item.TranslatePoint(new Point(item.Bounds.Width + 4, 0), list);
			}
		}
		else
		{
			PageCanvas pages = this.FindControl<PageCanvas>("Pages")!;
			target = pages;
			beside = this.isMenuAtPointer ? null : (pages.SelectedPlace() ?? new Rect(pages.Bounds.Size).WithHeight(0)).BottomLeft;
		}

		prompt.Done += (_, _) => flyout.Hide();
		flyout.Placement = beside is null ? PlacementMode.Pointer : PlacementMode.AnchorAndGravity;
		flyout.PlacementAnchor = PopupAnchor.TopLeft;
		flyout.PlacementGravity = PopupGravity.BottomRight;
		flyout.HorizontalOffset = beside?.X ?? 0;
		flyout.VerticalOffset = beside?.Y ?? 0;
		flyout.ShowAt(target);
	}

	/// <summary>
	/// Puts the focus on the name, to type over, or on <b>Cancel</b> when there's none, so Enter alone deletes nothing.
	/// </summary>
	/// <param name="sender">The flyout.</param>
	/// <param name="e">Nothing.</param>
	private void OnBlockPromptOpened(object? sender, EventArgs e)
	{
		if (sender is not Flyout { Content: Control content })
		{
			return;
		}

		Dispatcher.UIThread.Post(() =>
		{
			if (content.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(box => box.IsEffectivelyVisible) is TextBox name)
			{
				name.Focus();
				name.SelectAll();
			}
			else
			{
				content.GetVisualDescendants().OfType<Button>().LastOrDefault()?.Focus();
			}
		}, DispatcherPriority.Loaded);
	}

	/// <summary>
	/// Forgets what was asked when it closes without an answer, and gives the focus back to the pages, or to the
	/// toolbox's chosen tile when it was asked from there.
	/// </summary>
	/// <param name="sender">The flyout.</param>
	/// <param name="e">Nothing.</param>
	private void OnBlockPromptClosed(object? sender, EventArgs e)
	{
		this.ViewModel.BlockPrompt?.CancelCommand.Execute(null);
		bool fromTile = sender is Flyout { Target: ListBox };

		Dispatcher.UIThread.Post(() =>
		{
			ListBox list = this.ToolboxListForTests;

			if (!fromTile)
			{
				this.FindControl<Control>("Pages")!.Focus();
			}
			else if (this.ViewModel.Toolbox.SelectedTile is ToolboxTileViewModel tile && list.ContainerFromItem(tile) is Control item)
			{
				item.Focus();
			}
			else
			{
				list.Focus();
			}
		}, DispatcherPriority.Loaded);
	}

	/// <summary>
	/// Opens the menu of a block's tile: renaming it and deleting it, neither for one that's read-only.
	/// </summary>
	/// <param name="source">What the request came from.</param>
	/// <returns>Whether it came from a block's tile, and the menu was opened.</returns>
	private bool OpenBlockMenu(Visual? source)
	{
		if (DocumentDesigner.TileOf(source) is not { Saved: not null } tile || source?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not ListBoxItem item)
		{
			return false;
		}

		this.CloseTip();
		this.ViewModel.PutDown();
		this.ViewModel.Toolbox.SelectedTile = tile;

		ContextMenu menu = new ContextMenu { Placement = PlacementMode.RightEdgeAlignedTop };
		menu.Items.Add(ElementMenu.Item(DesignerStrings.MenuRenameBlock, this.ViewModel.RenameBlockCommand, tile, new KeyGesture(Key.F2)));
		menu.Items.Add(ElementMenu.Item(DesignerStrings.MenuDeleteBlock, this.ViewModel.DeleteBlockCommand, tile, new KeyGesture(Key.Delete)));
		this.BlockMenuForTests = menu;
		menu.Open(item);

		return true;
	}

	/// <summary>
	/// Renames or deletes the chosen block, as F2 and Delete do in the toolbox.
	/// </summary>
	/// <param name="key">The key.</param>
	/// <returns>Whether the key is one of those, on a block's tile.</returns>
	private bool OnBlockKey(Key key)
	{
		if (key is not (Key.F2 or Key.Delete) || this.ViewModel.Toolbox.SelectedTile is not { Saved: SavedBlock block } tile)
		{
			return false;
		}

		this.CloseTip();

		if (block.IsReadOnly)
		{
			this.ViewModel.SayReadOnly(block);
		}
		else if (key == Key.F2)
		{
			this.ViewModel.RenameBlockCommand.Execute(tile);
		}
		else
		{
			this.ViewModel.DeleteBlockCommand.Execute(tile);
		}

		return true;
	}
}
