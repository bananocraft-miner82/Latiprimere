using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Typing;
using Latiprimere.Documents.Designer.ViewModels;

namespace Latiprimere.Documents.Designer;

/// <content>
/// Typing on the pages (ADR 0081 as amended on 2026-12-26, step 5): the keys of the text box and its bar, and when it's
/// finished.
/// </content>
public sealed partial class DocumentDesigner
{
	/// <summary>Whether a key is waiting for what's being pasted.</summary>
	private bool isAfterPaste;

	/// <summary>Gets the layer a text is typed in, over the pages.</summary>
	internal TypingLayer TypingOver
	{
		get
		{
			return this.FindControl<TypingLayer>("TypingLayer")!;
		}
	}

	/// <summary>
	/// Puts the text box over the pages while a text is typed in, and watches its keys and its focus.
	/// </summary>
	private void WireTyping()
	{
		TypingLayer layer = this.TypingOver;
		layer.Watch(this.FindControl<PageCanvas>("Pages")!, this.ViewModel, typing => this.MakeTyping("TypingBar", typing), typing => this.MakeTyping("TypingList", typing));

		// Before the text box's own handling, as it uses Tab, Enter and the arrow keys itself
		layer.AddHandler(InputElement.KeyDownEvent, this.OnTypingKeyDown, RoutingStrategies.Tunnel);
		layer.AddHandler(InputElement.LostFocusEvent, this.OnTypingLostFocus, RoutingStrategies.Bubble, handledEventsToo: true);
		layer.AddHandler(InputElement.PointerWheelChangedEvent, this.OnTypingWheel, RoutingStrategies.Tunnel);

		// A barcode opened: its data, in the properties panel once that shows it
		this.ViewModel.DataOpened += (sender, e) => Dispatcher.UIThread.Post(this.FocusBarcodeData, DispatcherPriority.Loaded);
	}

	/// <summary>
	/// Makes the bar or the list for a text being typed in.
	/// </summary>
	/// <param name="template">Its template.</param>
	/// <param name="typing">The text.</param>
	/// <returns>The control.</returns>
	private Control MakeTyping(string template, TypingViewModel typing)
	{
		Control made = ((IDataTemplate)this.Resources[template]!).Build(typing)!;
		made.DataContext = typing;

		if (template == "TypingBar")
		{
			// Its size and colour are typed, stepped and picked as in the properties panel
			this.WireProperties(made);
		}

		return made;
	}

	/// <summary>
	/// Handles the keys that style, undo, go to the next text and finish, and those of the list of properties.
	/// </summary>
	/// <param name="sender">The layer.</param>
	/// <param name="e">The key.</param>
	private void OnTypingKeyDown(object? sender, KeyEventArgs e)
	{
		if (this.ViewModel.Typing is not TypingViewModel typing || this.TypingOver.Box is not TypingBox box)
		{
			return;
		}

		bool control = e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta);
		bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
		bool alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);

		if (!ReferenceEquals(e.Source, box))
		{
			this.OnTypingBarKeyDown(box, e);

			return;
		}

		box.Tell();

		if (e.Key is Key.Tab or Key.Escape && !control && !alt && !this.isAfterPaste && box.Pasting is { IsCompleted: false } pasting)
		{
			_ = this.PressAfterAsync(pasting, typing, e.Key, shift);
			e.Handled = true;

			return;
		}

		// AltGr is Ctrl+Alt on Windows, and types a character
		bool handled = !alt && (control ? DocumentDesigner.OnStyleKey(typing, e.Key, shift) : this.TypingKey(typing, e.Key, shift));

		if (handled)
		{
			e.Handled = true;
		}
	}

	/// <summary>
	/// Goes to the next text or finishes once what's being pasted is in the text, as the clipboard can take a while.
	/// Pressed again meanwhile, the key doesn't wait.
	/// </summary>
	/// <param name="pasting">The paste under way.</param>
	/// <param name="typing">What's typed.</param>
	/// <param name="key">The key.</param>
	/// <param name="shift">Whether Shift is held.</param>
	/// <returns>A task that ends when the key has been handled.</returns>
	private async Task PressAfterAsync(Task pasting, TypingViewModel typing, Key key, bool shift)
	{
		this.isAfterPaste = true;

		try
		{
			await pasting.ConfigureAwait(true);
		}
		finally
		{
			this.isAfterPaste = false;
		}

		if (ReferenceEquals(this.ViewModel.Typing, typing))
		{
			this.TypingKey(typing, key, shift);
		}
	}

	/// <summary>
	/// Handles a key with Ctrl, or Cmd: bold, italic, underline, undo and redo.
	/// </summary>
	/// <param name="typing">What's typed.</param>
	/// <param name="key">The key.</param>
	/// <param name="shift">Whether Shift is held.</param>
	/// <returns>Whether it was one of them.</returns>
	private static bool OnStyleKey(TypingViewModel typing, Key key, bool shift)
	{
		switch (key)
		{
			case Key.B when !shift:
				TypingViewModel.Toggle(typing.Bold);

				return true;

			case Key.I when !shift:
				TypingViewModel.Toggle(typing.Italic);

				return true;

			case Key.U when !shift:
				TypingViewModel.Toggle(typing.Underline);

				return true;

			case Key.Y:
			case Key.Z when shift:
				typing.Redo();

				return true;

			case Key.Z:
				typing.Undo();

				return true;

			default:
				return false;
		}
	}

	/// <summary>
	/// Handles a key alone or with Shift: in the list of properties, to the next text, to the bar, and to finish.
	/// </summary>
	/// <param name="typing">What's typed.</param>
	/// <param name="key">The key.</param>
	/// <param name="shift">Whether Shift is held.</param>
	/// <returns>Whether it was one of them; if not, the text box has it.</returns>
	private bool TypingKey(TypingViewModel typing, Key key, bool shift)
	{
		switch (key)
		{
			case Key.Up or Key.Down when typing.HasSuggestions && !shift:
				typing.StepSuggestion(key == Key.Down ? 1 : -1);

				return true;

			case Key.Enter or Key.Tab when typing.HasSuggestions && !shift:
				typing.UseSuggestion();

				return true;

			case Key.Escape when typing.HasSuggestions:
				typing.DismissSuggestions();

				return true;

			case Key.Escape:
				this.ViewModel.FinishTyping();

				return true;

			case Key.Tab:
				this.ViewModel.TypeInNext(shift);

				return true;

			case Key.F6:
				this.TypingOver.Bar?.GetVisualDescendants().OfType<InputElement>().FirstOrDefault(input => input.Focusable && input.IsEffectivelyVisible)?.Focus(NavigationMethod.Tab);

				return true;

			default:
				return false;
		}
	}

	/// <summary>
	/// Goes back to the words from the bar on F6, Esc, or Enter once a size is typed, and undoes and does again what was
	/// typed and styled, not the document's edits.
	/// </summary>
	/// <param name="box">The text box.</param>
	/// <param name="e">The key.</param>
	private void OnTypingBarKeyDown(TypingBox box, KeyEventArgs e)
	{
		if (e.Source is not Visual source || !this.TypingOver.IsVisualAncestorOf(source) || source.FindAncestorOfType<ComboBox>(includeSelf: true) is { IsDropDownOpen: true })
		{
			return;
		}

		if (e.Key == Key.F6 || (e.Key == Key.Escape && e.Source is not TextBox { DataContext: IValueBox { CanRevert: true } }))
		{
			box.Focus();
			e.Handled = true;
		}
		else if (e.Key is Key.Z or Key.Y
			&& (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta))
			&& !e.KeyModifiers.HasFlag(KeyModifiers.Alt)
			&& e.Source is not TextBox { DataContext: IValueBox { CanRevert: true } })
		{
			// A size half typed is the box's own to undo
			e.Handled = DocumentDesigner.OnStyleKey(box.Typing, e.Key, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
		}
		else if (e.Key == Key.Enter && e.Source is TextBox { DataContext: IValueBox typed })
		{
			typed.Commit();

			if (typed is not PropertyEditorViewModel { HasError: true })
			{
				box.Focus();
			}

			e.Handled = true;
		}
	}

	/// <summary>
	/// Goes back to the words when the bar's list of fonts closes.
	/// </summary>
	/// <param name="sender">The list.</param>
	/// <param name="e">Nothing.</param>
	private void OnTypingListClosed(object? sender, EventArgs e)
	{
		if (sender is Control list)
		{
			this.ReturnToWords(list);
		}
	}

	/// <summary>
	/// Goes back to the words from something in the bar whose list or picker has closed, for typing to go on, unless the
	/// focus has gone elsewhere by then.
	/// </summary>
	/// <param name="control">What had it open; one that isn't in the bar keeps the focus.</param>
	private void ReturnToWords(Control control)
	{
		if (!this.TypingOver.Holds(control))
		{
			return;
		}

		// Once it has given the focus back to the control
		Dispatcher.UIThread.Post(
			() =>
			{
				if (this.TypingOver.Holds(control) && (control.IsKeyboardFocusWithin || TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is null))
				{
					this.TypingOver.Box?.Focus();
				}
			},
			DispatcherPriority.Input);
	}

	/// <summary>
	/// Finishes typing when the focus goes elsewhere in the window: not to the bar or what it opens, nor when the window
	/// itself loses it.
	/// </summary>
	/// <param name="sender">The layer.</param>
	/// <param name="e">Where it goes.</param>
	private void OnTypingLostFocus(object? sender, FocusChangedEventArgs e)
	{
		if (this.ViewModel.Typing is TypingViewModel typing && e.NewFocusedElement is Visual next && !this.TypingOver.Holds(next))
		{
			this.TypingOver.Box?.Tell();

			// Not while the focus is still moving, unless it has come back by then
			if (this.ViewModel.Typing == typing)
			{
				this.ViewModel.FinishTyping();
			}
		}
	}

	/// <summary>
	/// Zooms with Ctrl and the wheel over the text box, as over the pages.
	/// </summary>
	/// <param name="sender">The layer.</param>
	/// <param name="e">The wheel.</param>
	private void OnTypingWheel(object? sender, PointerWheelEventArgs e)
	{
		if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Delta.Y != 0)
		{
			(e.Delta.Y > 0 ? this.ViewModel.Canvas.ZoomInCommand : this.ViewModel.Canvas.ZoomOutCommand).Execute(null);
			e.Handled = true;
		}
	}

	/// <summary>
	/// Puts the property clicked in the list in the text.
	/// </summary>
	/// <param name="sender">The list.</param>
	/// <param name="e">The click.</param>
	private void OnSuggestionTapped(object? sender, TappedEventArgs e)
	{
		if (this.ViewModel.Typing is TypingViewModel typing && (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not null)
		{
			typing.UseSuggestion();
			this.TypingOver.Box?.Focus();
			e.Handled = true;
		}
	}

	/// <summary>
	/// Goes to the chosen barcode's data in the properties panel.
	/// </summary>
	private void FocusBarcodeData()
	{
		Control? data = this.FindControl<ItemsControl>("PropertiesList")!.GetVisualDescendants()
			.OfType<Control>()
			.FirstOrDefault(control => control is TextBox or ComboBox
				&& control.DataContext is PropertyEditorViewModel editor
				&& editor.Name == DesignerStrings.PropertyData
				&& control.IsEffectivelyVisible);

		data?.Focus(NavigationMethod.Tab);
		(data as TextBox)?.SelectAll();
	}
}
