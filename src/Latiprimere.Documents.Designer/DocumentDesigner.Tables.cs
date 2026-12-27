using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Latiprimere.Documents.Designer;

/// <content>
/// The choice of columns for a table made from a model's list, which opens where the list is dropped, or at its button
/// (ADR 0081, VD-8 step 4).
/// </content>
public sealed partial class DocumentDesigner
{
	/// <summary>Whether a property is being dropped on the pages now, so the choice opens at the pointer.</summary>
	private bool isFieldDropped;

	/// <summary>
	/// Opens the choice of columns.
	/// </summary>
	/// <param name="sender">The view model.</param>
	/// <param name="e">Nothing.</param>
	private void OnMakingTable(object? sender, EventArgs e)
	{
		Control pages = this.FindControl<Control>("Pages")!;

		if (FlyoutBase.GetAttachedFlyout(pages) is not Flyout flyout || this.ViewModel.MakeTable is not { } asked)
		{
			return;
		}

		asked.Done += (_, _) => flyout.Hide();
		flyout.Placement = this.isFieldDropped ? PlacementMode.Pointer : PlacementMode.TopEdgeAlignedLeft;
		flyout.ShowAt(this.isFieldDropped ? pages : this.FindControl<Control>("MakeTableButton")!);
	}

	/// <summary>
	/// Puts the focus on the first value when the choice opens.
	/// </summary>
	/// <param name="sender">The flyout.</param>
	/// <param name="e">Nothing.</param>
	private void OnMakeTableOpened(object? sender, EventArgs e)
	{
		if (sender is Flyout { Content: Control content })
		{
			Dispatcher.UIThread.Post(() => content.GetVisualDescendants().OfType<CheckBox>().FirstOrDefault()?.Focus(), DispatcherPriority.Loaded);
		}
	}

	/// <summary>
	/// Forgets the choice when it closes without an answer, and gives the pages the focus.
	/// </summary>
	/// <param name="sender">The flyout.</param>
	/// <param name="e">Nothing.</param>
	private void OnMakeTableClosed(object? sender, EventArgs e)
	{
		this.ViewModel.MakeTable?.CancelCommand.Execute(null);
		this.FindControl<Control>("Pages")!.Focus();
	}
}
