using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.ViewModels;

namespace Latiprimere.Documents.Designer;

/// <content>
/// The properties panel's editors (ADR 0081, VD-8 step 2): what's typed is committed on Enter or when the focus leaves
/// it, and put back with Esc; up and down step a number; and a colour picked is used when its picker closes.
/// </content>
public sealed partial class DocumentDesigner
{
	/// <summary>Whether Shift is held as a number's up or down button is pressed, for the smaller step.</summary>
	private bool isFineSpin;

	/// <summary>
	/// Watches the keys, the pointer and the focus in the properties panel.
	/// </summary>
	/// <param name="list">The panel's list, or the bar over a text being typed in.</param>
	private void WireProperties(Control list)
	{
		// Before the boxes' own handling, as a text box uses up, down and Esc itself
		list.AddHandler(InputElement.KeyDownEvent, this.OnPropertyKeyDown, RoutingStrategies.Tunnel);
		list.AddHandler(InputElement.KeyUpEvent, this.OnPropertyKeyUp, RoutingStrategies.Tunnel);
		list.AddHandler(InputElement.LostFocusEvent, this.OnPropertyLostFocus, RoutingStrategies.Bubble, handledEventsToo: true);

		// Pressed before the button steps, and let go after
		list.AddHandler(InputElement.PointerPressedEvent, this.OnPropertyPressed, RoutingStrategies.Tunnel);
		list.AddHandler(InputElement.PointerReleasedEvent, this.OnPropertyReleased, RoutingStrategies.Bubble, handledEventsToo: true);
		list.AddHandler(InputElement.PointerCaptureLostEvent, this.OnPropertyCaptureLost, RoutingStrategies.Direct | RoutingStrategies.Bubble, handledEventsToo: true);
	}

	/// <summary>
	/// Finds the box an event in the panel came from.
	/// </summary>
	/// <param name="sender">The panel's list.</param>
	/// <param name="e">The event.</param>
	/// <returns>The box, or <see langword="null"/> if it's none, or something open over the panel, such as a list or a
	/// colour picker, which has its own keys.</returns>
	private static IValueBox? BoxOf(object? sender, RoutedEventArgs e)
	{
		return sender is Visual list && e.Source is StyledElement { DataContext: IValueBox box } and Visual source && list.IsVisualAncestorOf(source) ? box : null;
	}

	/// <summary>
	/// Commits, puts back or steps what's typed.
	/// </summary>
	/// <param name="sender">The panel's list.</param>
	/// <param name="e">The key.</param>
	private void OnPropertyKeyDown(object? sender, KeyEventArgs e)
	{
		if (DocumentDesigner.BoxOf(sender, e) is not IValueBox box
			|| (e.Source as Visual)?.FindAncestorOfType<ComboBox>(includeSelf: true) is { IsDropDownOpen: true })
		{
			return;
		}

		bool control = e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta);
		bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
		bool alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);

		switch (e.Key)
		{
			case Key.Enter when e.Source is TextBox && (control || !box.IsMultiline):
				box.Commit();
				e.Handled = true;

				break;

			case Key.Escape when box.CanRevert:
				box.Revert();
				e.Handled = true;

				break;

			// Several values, emptied to take them away
			case Key.Delete or Key.Back when !control && !alt && box.Clear():
				e.Handled = true;

				break;

			case Key.Up or Key.Down when box is INumberBox number && !control && !alt:
				this.ViewModel.StartStepping();
				number.Step(e.Key == Key.Up, shift);
				e.Handled = true;

				break;

			// A number's steps aren't typed, so the box knows nothing of them to undo; the document does
			case Key.Z or Key.Y when box is INumberBox { CanRevert: false } && control && !alt:
				System.Windows.Input.ICommand command = e.Key == Key.Y || shift ? this.ViewModel.RedoCommand : this.ViewModel.UndoCommand;

				if (command.CanExecute(null))
				{
					command.Execute(null);
				}

				e.Handled = true;

				break;
		}
	}

	/// <summary>
	/// Ends the steps of a key held down.
	/// </summary>
	/// <param name="sender">The panel's list.</param>
	/// <param name="e">The key.</param>
	private void OnPropertyKeyUp(object? sender, KeyEventArgs e)
	{
		if (e.Key is Key.Up or Key.Down)
		{
			this.ViewModel.EndStepping();
		}
	}

	/// <summary>
	/// Commits what's typed when the focus leaves its box.
	/// </summary>
	/// <param name="sender">The panel's list.</param>
	/// <param name="e">What had the focus.</param>
	private void OnPropertyLostFocus(object? sender, FocusChangedEventArgs e)
	{
		this.ViewModel.EndStepping();

		// Not yet when it goes to the box's own list
		ComboBox? list = (e.Source as Visual)?.FindAncestorOfType<ComboBox>(includeSelf: true);

		if (list is { IsDropDownOpen: true } || (list is not null && e.NewFocusedElement is Visual next && list.IsVisualAncestorOf(next)))
		{
			return;
		}

		if (e.Source is TextBox or ComboBox)
		{
			DocumentDesigner.BoxOf(sender, e)?.Commit();
		}
	}

	/// <summary>
	/// Starts the steps of a number's button held down.
	/// </summary>
	/// <param name="sender">The panel's list.</param>
	/// <param name="e">The press.</param>
	private void OnPropertyPressed(object? sender, PointerPressedEventArgs e)
	{
		this.isFineSpin = e.KeyModifiers.HasFlag(KeyModifiers.Shift);

		if (e.Source is Visual source && source.FindAncestorOfType<ButtonSpinner>(includeSelf: true) is not null)
		{
			this.ViewModel.StartStepping();
		}
	}

	/// <summary>
	/// Ends them when it's let go.
	/// </summary>
	/// <param name="sender">The panel's list.</param>
	/// <param name="e">The release.</param>
	private void OnPropertyReleased(object? sender, PointerReleasedEventArgs e)
	{
		this.ViewModel.EndStepping();
		this.isFineSpin = false;
	}

	/// <summary>
	/// Ends them when the press is taken away.
	/// </summary>
	/// <param name="sender">The panel's list.</param>
	/// <param name="e">Nothing.</param>
	private void OnPropertyCaptureLost(object? sender, PointerCaptureLostEventArgs e)
	{
		this.ViewModel.EndStepping();
		this.isFineSpin = false;
	}

	/// <summary>
	/// Steps a number by its buttons, or the wheel.
	/// </summary>
	/// <param name="sender">The number's box.</param>
	/// <param name="e">Which way.</param>
	private void OnNumberSpin(object? sender, SpinEventArgs e)
	{
		if (sender is Control { DataContext: INumberBox number })
		{
			number.Step(e.Direction == SpinDirection.Increase, this.isFineSpin);
			e.Handled = true;
		}
	}

	/// <summary>
	/// Changes a path to the one chosen in its list.
	/// </summary>
	/// <param name="sender">The box.</param>
	/// <param name="e">Nothing.</param>
	private void OnPathListClosed(object? sender, EventArgs e)
	{
		if (sender is Control { DataContext: PathPropertyEditorViewModel path })
		{
			path.Commit();
		}
	}

	/// <summary>
	/// Changes a colour to the one in its picker when the picker closes; Esc has put back what was there.
	/// </summary>
	/// <param name="sender">The picker's flyout.</param>
	/// <param name="e">Nothing.</param>
	private void OnColorPickerClosed(object? sender, EventArgs e)
	{
		if (sender is Flyout { Target: Control { DataContext: ColorPropertyEditorViewModel color } button })
		{
			color.Commit();
			this.ReturnToWords(button);
		}
	}

	/// <summary>
	/// Puts back the colour there was on Esc in the picker, which then closes.
	/// </summary>
	/// <param name="sender">What's in the picker.</param>
	/// <param name="e">The key.</param>
	private void OnColorPickerKeyDown(object? sender, KeyEventArgs e)
	{
		if (e.Key == Key.Escape && sender is Control { DataContext: ColorPropertyEditorViewModel color } control)
		{
			color.Revert();
			DocumentDesigner.CloseFlyout(control);
			e.Handled = true;
		}
	}

	/// <summary>
	/// Uses the colour in the picker, and closes it.
	/// </summary>
	/// <param name="sender">The button.</param>
	/// <param name="e">Nothing.</param>
	private void OnUseColorClick(object? sender, RoutedEventArgs e)
	{
		if (sender is Control { DataContext: ColorPropertyEditorViewModel color } control)
		{
			color.UsePicked();
			DocumentDesigner.CloseFlyout(control);
		}
	}

	/// <summary>
	/// Takes the colour away, and closes the picker.
	/// </summary>
	/// <param name="sender">The button.</param>
	/// <param name="e">Nothing.</param>
	private void OnNoColorClick(object? sender, RoutedEventArgs e)
	{
		if (sender is Control { DataContext: ColorPropertyEditorViewModel color } control)
		{
			color.Use(string.Empty);
			DocumentDesigner.CloseFlyout(control);
		}
	}

	/// <summary>
	/// Uses a colour used before, and closes the picker.
	/// </summary>
	/// <param name="sender">The colour's button.</param>
	/// <param name="e">Nothing.</param>
	private void OnRecentColorClick(object? sender, RoutedEventArgs e)
	{
		if (sender is Control { DataContext: RecentColor recent } control
			&& control.FindLogicalAncestorOfType<ItemsControl>()?.DataContext is ColorPropertyEditorViewModel color)
		{
			color.Use(recent.Hex);
			DocumentDesigner.CloseFlyout(control);
		}
	}

	/// <summary>
	/// Closes the flyout a control is in.
	/// </summary>
	/// <param name="control">The control.</param>
	private static void CloseFlyout(Control control)
	{
		control.GetLogicalAncestors().OfType<Button>().FirstOrDefault(button => button.Flyout is { IsOpen: true })?.Flyout!.Hide();
	}
}
