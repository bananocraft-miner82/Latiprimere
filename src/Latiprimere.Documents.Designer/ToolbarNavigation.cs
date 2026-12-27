using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Latiprimere.Documents.Designer;

/// <summary>
/// Makes a panel of buttons a toolbar for the keyboard (ADR 0081, D12): one stop for Tab, at the button used last, with
/// the arrow keys, Home and End to move between its buttons. Latiprimere Designer compiles this file too, for its own
/// toolbar, so both work alike.
/// </summary>
internal static class ToolbarNavigation
{
	/// <summary>
	/// Makes a panel of buttons a toolbar.
	/// </summary>
	/// <param name="toolbar">The panel.</param>
	public static void Attach(Panel toolbar)
	{
		ArgumentNullException.ThrowIfNull(toolbar);

		KeyboardNavigation.SetTabNavigation(toolbar, KeyboardNavigationMode.Once);
		toolbar.AddHandler(InputElement.KeyDownEvent, ToolbarNavigation.OnKeyDown);
		toolbar.AddHandler(InputElement.GotFocusEvent, ToolbarNavigation.OnGotFocus);
		toolbar.AddHandler(InputElement.LostFocusEvent, ToolbarNavigation.OnLostFocus);
	}

	/// <summary>
	/// Puts the focus in a toolbar: on the button used last, or the first that can be used.
	/// </summary>
	/// <param name="toolbar">The toolbar.</param>
	/// <returns>Whether it has a button to focus.</returns>
	public static bool Focus(Panel toolbar)
	{
		ArgumentNullException.ThrowIfNull(toolbar);

		List<Button> buttons = ToolbarNavigation.Buttons(toolbar);
		Button? last = KeyboardNavigation.GetTabOnceActiveElement(toolbar) as Button;
		Button? button = last is not null && buttons.Contains(last) ? last : buttons.FirstOrDefault();

		return button?.Focus(NavigationMethod.Directional) ?? false;
	}

	/// <summary>
	/// Lists the buttons that can be used now, in order.
	/// </summary>
	/// <param name="toolbar">The toolbar.</param>
	/// <returns>The buttons.</returns>
	private static List<Button> Buttons(Panel toolbar)
	{
		return toolbar.GetVisualDescendants().OfType<Button>().Where(button => button.Focusable && button.IsEffectivelyVisible && button.IsEffectivelyEnabled).ToList();
	}

	/// <summary>
	/// Moves between the buttons, round from the last to the first.
	/// </summary>
	/// <param name="sender">The toolbar.</param>
	/// <param name="e">The key.</param>
	private static void OnKeyDown(object? sender, KeyEventArgs e)
	{
		if (e.KeyModifiers != KeyModifiers.None || sender is not Panel toolbar || (e.Source as Button) is not Button from)
		{
			return;
		}

		List<Button> buttons = ToolbarNavigation.Buttons(toolbar);
		int at = buttons.IndexOf(from);

		if (at < 0)
		{
			return;
		}

		Button? to = e.Key switch
		{
			Key.Right => buttons[(at + 1) % buttons.Count],
			Key.Left  => buttons[(at + buttons.Count - 1) % buttons.Count],
			Key.Home  => buttons[0],
			Key.End   => buttons[^1],
			_         => null,
		};

		if (to is not null)
		{
			to.Focus(NavigationMethod.Directional);
			e.Handled = true;
		}
	}

	/// <summary>
	/// Remembers the button that has the focus, for Tab to come back to.
	/// </summary>
	/// <param name="sender">The toolbar.</param>
	/// <param name="e">The focus.</param>
	private static void OnGotFocus(object? sender, FocusChangedEventArgs e)
	{
		if (sender is Panel toolbar && e.Source is Button button)
		{
			KeyboardNavigation.SetTabOnceActiveElement(toolbar, button);
		}
	}

	/// <summary>
	/// Keeps the focus in the toolbar when its button can't be used any more, such as Undo after the last edit is
	/// undone, which would leave the keyboard nowhere.
	/// </summary>
	/// <param name="sender">The toolbar.</param>
	/// <param name="e">What had the focus.</param>
	private static void OnLostFocus(object? sender, FocusChangedEventArgs e)
	{
		if (sender is not Panel toolbar || e.NewFocusedElement is not null || e.Source is not Button { IsEffectivelyEnabled: false } button)
		{
			return;
		}

		// Once every button knows whether it can be used now
		Dispatcher.UIThread.Post(
			() =>
			{
				if (TopLevel.GetTopLevel(toolbar)?.FocusManager?.GetFocusedElement() is not null)
				{
					return;
				}

				List<Button> all = toolbar.GetVisualDescendants().OfType<Button>().ToList();
				int at = all.IndexOf(button);
				List<Button> usable = ToolbarNavigation.Buttons(toolbar);
				Button? nearest = usable.FirstOrDefault(other => all.IndexOf(other) > at) ?? usable.LastOrDefault();
				nearest?.Focus(NavigationMethod.Directional);
			},
			DispatcherPriority.Input);
	}
}
