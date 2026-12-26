using System.Collections;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.ViewModels;

namespace Latiprimere.Documents.Designer;

/// <summary>
/// Choosing several items in the outline (ADR 0081 as amended on 2026-12-26). What can be chosen together is the view
/// model's to say, so the outline's own ways of choosing several are taken over here, and it's shown what's chosen.
/// </summary>
public sealed partial class DocumentDesigner
{
	/// <summary>The item pressed with Ctrl or Shift, or one of several chosen: what a click does to it waits until
	/// it's let go, as it may be dragged.</summary>
	private (OutlineNodeViewModel Node, KeyModifiers Keys)? pressedToChoose;

	/// <summary>Whether the outline is being shown what's chosen, so its changes aren't the user choosing.</summary>
	private bool isShowingChosen;

	/// <summary>
	/// Watches the outline's presses and keys before the outline does.
	/// </summary>
	/// <param name="outline">The outline.</param>
	private void WireChoosing(TreeView outline)
	{
		outline.AddHandler(InputElement.PointerPressedEvent, this.OnOutlineChoosing, RoutingStrategies.Tunnel);
		outline.AddHandler(InputElement.PointerReleasedEvent, this.OnOutlineChosen, RoutingStrategies.Tunnel, handledEventsToo: true);
		outline.AddHandler(InputElement.KeyDownEvent, this.OnOutlineKeyDown, RoutingStrategies.Tunnel);
		outline.SelectionChanged += this.OnOutlineSelectionChanged;
		this.ViewModel.ChosenChanged += (_, _) => this.ShowChosen(outline);
		this.ShowChosen(outline);
	}

	/// <summary>
	/// Gets a value indicating whether an item is one of several chosen.
	/// </summary>
	/// <param name="node">The item.</param>
	/// <returns>Whether it is.</returns>
	private bool IsOneOfSeveral(OutlineNodeViewModel node)
	{
		return this.ViewModel.AreSeveralChosen && this.ViewModel.ChosenNodes.Contains(node);
	}

	/// <summary>
	/// Holds back a press that adds to what's chosen, or that may start dragging several.
	/// </summary>
	/// <param name="sender">The outline.</param>
	/// <param name="e">The press.</param>
	private void OnOutlineChoosing(object? sender, PointerPressedEventArgs e)
	{
		this.pressedToChoose = null;

		if (sender is not TreeView outline || !e.GetCurrentPoint(outline).Properties.IsLeftButtonPressed || e.Source is not Visual source
			|| DocumentDesigner.ItemOf(source) is not (_, OutlineNodeViewModel node))
		{
			return;
		}

		// An item's arrow opens and closes it, whatever's held down
		bool onArrow = source is ToggleButton || source.FindAncestorOfType<ToggleButton>() is not null;
		bool adds = node.Target.Kind == OutlineTargetKind.Element && (DocumentDesigner.IsCopying(e.KeyModifiers) || e.KeyModifiers.HasFlag(KeyModifiers.Shift));

		if (onArrow || (!adds && !this.IsOneOfSeveral(node)))
		{
			return;
		}

		this.pressedToChoose = (node, e.KeyModifiers);
		outline.TreeContainerFromItem(node)?.Focus();
		e.Handled = true;
	}

	/// <summary>
	/// Chooses what was pressed, now that it's let go and wasn't dragged.
	/// </summary>
	/// <param name="sender">The outline.</param>
	/// <param name="e">The release.</param>
	private void OnOutlineChosen(object? sender, PointerReleasedEventArgs e)
	{
		if (this.pressedToChoose is not (OutlineNodeViewModel node, KeyModifiers keys))
		{
			return;
		}

		this.pressedToChoose = null;

		if (this.wasDragged)
		{
			return;
		}

		if (node.Target is { Kind: OutlineTargetKind.Element, Path: ElementPath path } && DocumentDesigner.IsCopying(keys))
		{
			this.ViewModel.Toggle(path);
		}
		else if (node.Target is { Kind: OutlineTargetKind.Element, Path: ElementPath to } && keys.HasFlag(KeyModifiers.Shift))
		{
			this.ViewModel.ChooseTo(to);
		}
		else if (node.Target.Path is ElementPath only)
		{
			this.ViewModel.Choose(only);
		}

		e.Handled = true;
	}

	/// <summary>
	/// Takes the outline's keys that choose several: Shift with Up and Down, Ctrl+Space and Ctrl+A.
	/// </summary>
	/// <param name="sender">The outline.</param>
	/// <param name="e">The key.</param>
	private void OnOutlineKeyDown(object? sender, KeyEventArgs e)
	{
		if (sender is not TreeView outline)
		{
			return;
		}

		bool control = e.KeyModifiers is KeyModifiers.Control or KeyModifiers.Meta;

		if (e.Key is Key.Up or Key.Down && e.KeyModifiers == KeyModifiers.Shift)
		{
			if (this.ViewModel.StepRange(e.Key == Key.Down ? 1 : -1) && this.ViewModel.SelectedNode is OutlineNodeViewModel last)
			{
				// The arrow keys go on from the item chosen last
				outline.TreeContainerFromItem(last)?.Focus();
			}

			e.Handled = true;
		}
		else if (e.Key == Key.Space && control)
		{
			if ((e.Source as Visual)?.FindAncestorOfType<TreeViewItem>(includeSelf: true)?.DataContext is OutlineNodeViewModel { Target: { Kind: OutlineTargetKind.Element, Path: ElementPath path } })
			{
				this.ViewModel.Toggle(path);
			}

			e.Handled = true;
		}
		else if (e.Key == Key.A && control)
		{
			if (this.ViewModel.ChooseAllCommand.CanExecute(null))
			{
				this.ViewModel.ChooseAllCommand.Execute(null);
			}

			e.Handled = true;
		}
	}

	/// <summary>
	/// Chooses the item that a click or an arrow key chose in the outline.
	/// </summary>
	/// <param name="sender">The outline.</param>
	/// <param name="e">What changed.</param>
	private void OnOutlineSelectionChanged(object? sender, SelectionChangedEventArgs e)
	{
		// Choosing one takes the old one away first, and something is always chosen, so none is passed over
		if (!this.isShowingChosen && sender is TreeView { SelectedItem: OutlineNodeViewModel node })
		{
			this.ViewModel.SelectedNode = node;
		}
	}

	/// <summary>
	/// Shows in the outline which items are chosen. It isn't bound, as a binding would take what the outline says on
	/// the way there, with only some of them changed, for the user's choice.
	/// </summary>
	/// <param name="outline">The outline.</param>
	private void ShowChosen(TreeView outline)
	{
		if (this.isShowingChosen)
		{
			return;
		}

		this.isShowingChosen = true;

		try
		{
			this.ShowChosenNodes(outline);
		}
		finally
		{
			this.isShowingChosen = false;
		}
	}

	/// <summary>
	/// Makes the outline's chosen items the view model's.
	/// </summary>
	/// <param name="outline">The outline.</param>
	private void ShowChosenNodes(TreeView outline)
	{
		IList shown = outline.SelectedItems;
		IReadOnlyList<OutlineNodeViewModel> chosen = this.ViewModel.ChosenNodes;

		// The one chosen last first: it's the one scrolled to, and it's chosen alone until the others are added
		OutlineNodeViewModel? last = chosen.Count > 0 ? chosen[0] : null;

		if (!ReferenceEquals(outline.SelectedItem, last))
		{
			outline.SelectedItem = last;
		}

		foreach (OutlineNodeViewModel node in chosen.Where(node => !shown.Contains(node)))
		{
			shown.Add(node);
		}

		foreach (object? node in shown.Cast<object?>().Where(node => node is not OutlineNodeViewModel item || !chosen.Contains(item)).ToList())
		{
			shown.Remove(node);
		}
	}
}
