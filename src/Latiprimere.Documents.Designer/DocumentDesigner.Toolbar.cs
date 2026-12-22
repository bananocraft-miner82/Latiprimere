using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Latiprimere.Documents.Designer;

/// <content>
/// The toolbar (ADR 0081, VD-8 step 3): F6 goes to it from anywhere in the designer, and F6 or Esc in it goes back.
/// </content>
public sealed partial class DocumentDesigner
{
	/// <summary>What had the focus before the toolbar was given it, to go back to.</summary>
	private InputElement? beforeToolbar;

	/// <summary>Gets the toolbar.</summary>
	private Panel Toolbar
	{
		get
		{
			return this.FindControl<Panel>("DesignerToolbar")!;
		}
	}

	/// <summary>
	/// Goes to the toolbar, or back from it.
	/// </summary>
	/// <param name="source">Where the key was pressed.</param>
	/// <returns>Whether the key is used: not in the toolbar, where an application with a toolbar of its own can take it,
	/// and the focus goes back only if nothing does.</returns>
	private bool OnToolbarKey(object? source)
	{
		// Something open over the designer, such as a menu or a colour picker, keeps the focus
		if (source is not InputElement from || !this.IsVisualAncestorOf(from))
		{
			return false;
		}

		if (!this.Toolbar.IsVisualAncestorOf(from))
		{
			this.beforeToolbar = from;

			return ToolbarNavigation.Focus(this.Toolbar);
		}

		Dispatcher.UIThread.Post(
			() =>
			{
				if (from.IsFocused)
				{
					this.LeaveToolbar();
				}
			},
			DispatcherPriority.Input);

		return false;
	}

	/// <summary>
	/// Goes back from the toolbar on Esc.
	/// </summary>
	/// <param name="sender">The toolbar.</param>
	/// <param name="e">The key.</param>
	private void OnToolbarKeyDown(object? sender, KeyEventArgs e)
	{
		if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
		{
			this.LeaveToolbar();
			e.Handled = true;
		}
	}

	/// <summary>
	/// Puts the focus back where it was before the toolbar, or on the pages if that's gone.
	/// </summary>
	private void LeaveToolbar()
	{
		if (this.beforeToolbar is InputElement before && this.IsVisualAncestorOf(before) && before.Focus(NavigationMethod.Tab))
		{
			return;
		}

		this.GetVisualDescendants().OfType<PageCanvas>().First().Focus(NavigationMethod.Tab);
	}
}
