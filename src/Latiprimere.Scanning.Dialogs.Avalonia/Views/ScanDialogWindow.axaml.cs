using System.ComponentModel;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;
using Latiprimere.Scanning.Dialogs.Avalonia.Resources;
using Latiprimere.Scanning.Dialogs.Avalonia.Scans;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Views;

/// <summary>
/// The scan dialog's window (ADR 0099), with its page tools (ADR 0103) and the menus that turn several pages (ADR 0104).
/// </summary>
internal sealed class ScanDialogWindow : Window
{
	/// <summary>The dialog's logic, or <see langword="null"/> in a designer.</summary>
	private readonly ScanDialogModel? model;

	/// <summary>The pages, small.</summary>
	private readonly ListBox pages;

	/// <summary>The button that scans.</summary>
	private readonly Button scan;

	/// <summary>The button that gives the pages to the app.</summary>
	private readonly Button done;

	/// <summary>The button that cancels.</summary>
	private readonly Button cancel;

	/// <summary>The button that deletes the page chosen.</summary>
	private readonly Button delete;

	/// <summary>The menus beside the buttons that turn a page, for the odd and the even ones.</summary>
	private readonly FlyoutBase[] menus;

	/// <summary>What shows those menus, once its keys are followed.</summary>
	private readonly HashSet<MenuFlyoutPresenter> followed = [];

	/// <summary>The button that starts adjusting the page chosen.</summary>
	private readonly Button adjust;

	/// <summary>The first number while a page is adjusted.</summary>
	private readonly NumericUpDown cropLeft;

	/// <summary>The frame around what is kept of the page that is adjusted.</summary>
	private readonly CropFrame frame;

	/// <summary>The button that goes on with the pages after all.</summary>
	private readonly Button keep;

	/// <summary>The keys that do something with the page chosen, wherever the keyboard is beside the settings.</summary>
	private readonly List<(KeyGesture Gesture, ICommand Command)> shortcuts = [];

	/// <summary>Drags pages, or <see langword="null"/> in a designer.</summary>
	private readonly PageDragger? dragger;

	/// <summary>The key that has just pressed a button, deleted a page or cancelled something, until it is let go of.</summary>
	private readonly KeyHold holding = new KeyHold();

	/// <summary>Whether the logic has asked for the window to close.</summary>
	private bool isDone;

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanDialogWindow"/> class, which Avalonia's designer needs.
	/// </summary>
	public ScanDialogWindow()
	{
		AvaloniaXamlLoader.Load(this);

		// All are in the window's own XAML
		this.pages = this.FindControl<ListBox>("PagesBox")!;
		this.scan = this.FindControl<Button>("ScanButton")!;
		this.done = this.FindControl<Button>("DoneButton")!;
		this.cancel = this.FindControl<Button>("CancelButton")!;
		this.delete = this.FindControl<Button>("DeleteButton")!;
		this.keep = this.FindControl<Button>("KeepButton")!;
		this.adjust = this.FindControl<Button>("AdjustButton")!;
		this.cropLeft = this.FindControl<NumericUpDown>("CropLeftBox")!;
		this.frame = this.FindControl<CropFrame>("CropFrame")!;
		this.menus = [this.FindControl<Button>("TurnLeftMoreButton")!.Flyout!, this.FindControl<Button>("TurnRightMoreButton")!.Flyout!];
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanDialogWindow"/> class.
	/// </summary>
	/// <param name="model">The dialog's logic.</param>
	/// <param name="buttons">What is on the buttons under a page.</param>
	public ScanDialogWindow(ScanDialogModel model, PageButtonStyle buttons = PageButtonStyle.Icons)
		: this()
	{
		ArgumentNullException.ThrowIfNull(model);

		this.model = model;
		this.DataContext = model;
		this.dragger = new PageDragger(this.pages, this.FindControl<Border>("DropLine")!, model.Pages); // In the window's own XAML
		Grid side = this.FindControl<Grid>("PagesSide")!; // Likewise
		_ = new PageWheel(side, model.Pages, this.dragger);
		this.LabelButtons(buttons);

		// Ctrl, or Command on a Mac
		KeyModifiers command = Application.Current?.PlatformSettings?.HotkeyConfiguration.CommandModifiers ?? KeyModifiers.Control;
		this.AddShortcut("TurnLeftButton", new KeyGesture(Key.L, command), model.Pages.TurnLeftCommand);
		this.AddShortcut("TurnRightButton", new KeyGesture(Key.R, command), model.Pages.TurnRightCommand);
		this.AddShortcut("EarlierButton", new KeyGesture(Key.Up, KeyModifiers.Alt), model.Pages.MoveEarlierCommand);
		this.AddShortcut("LaterButton", new KeyGesture(Key.Down, KeyModifiers.Alt), model.Pages.MoveLaterCommand);
		this.AddShortcut("DeleteButton", new KeyGesture(Key.Delete), model.Pages.DeleteCommand);

		// Before the list and the buttons, which use some of these keys themselves
		this.AddHandler(InputElement.KeyDownEvent, this.Window_KeyDown, RoutingStrategies.Tunnel);
		this.AddHandler(InputElement.KeyUpEvent, this.Window_KeyUp, RoutingStrategies.Tunnel);
		side.AddHandler(InputElement.KeyDownEvent, this.PagesSide_KeyDown, RoutingStrategies.Tunnel);
		side.AddHandler(InputElement.GotFocusEvent, ScanDialogWindow.PagesSide_GotFocus);
		side.AddHandler(InputElement.LostFocusEvent, ScanDialogWindow.PagesSide_LostFocus);
		this.FindControl<ScrollViewer>("ToolsBox")!.AddHandler(InputElement.KeyDownEvent, ScanDialogWindow.ToolsBox_KeyDown, RoutingStrategies.Tunnel); // Likewise

		foreach (FlyoutBase menu in this.menus)
		{
			menu.Opened += this.Menu_Opened;
		}

		this.Deactivated += this.Window_Deactivated;
		model.PropertyChanged += this.Model_PropertyChanged;
		model.CloseRequested += this.Model_CloseRequested;
		model.Pages.PropertyChanged += this.Pages_PropertyChanged;
	}

	/// <summary>
	/// Makes the window no larger than the screen has room for, as with large scaling: Avalonia only moves it there. Its
	/// settings scroll, so the buttons stay in sight.
	/// </summary>
	/// <param name="screen">The size of the screen without its taskbar, in the window's own units.</param>
	public void LimitTo(Size screen)
	{
		(double width, double height) = DialogRoom.Find(screen.Width, screen.Height);
		this.MinWidth = Math.Min(this.MinWidth, width);
		this.MinHeight = Math.Min(this.MinHeight, height);
		this.Width = Math.Min(this.Width, width);
		this.Height = Math.Min(this.Height, height);
	}

	/// <inheritdoc/>
	protected override void OnOpened(EventArgs e)
	{
		base.OnOpened(e);

		// It says itself what fails
		_ = this.model?.StartAsync();
	}

	/// <inheritdoc/>
	protected override void OnClosing(WindowClosingEventArgs e)
	{
		ArgumentNullException.ThrowIfNull(e);

		// Closing the window stops what is going on and asks about the pages, as the button does. When the app or the computer is
		// closing, there is no time for that
		if (this.model is ScanDialogModel current
			&& (current.IsBusy || current.HasPages)
			&& !this.isDone
			&& e.CloseReason is WindowCloseReason.WindowClosing or WindowCloseReason.Undefined)
		{
			e.Cancel = true;
			current.Abandon();
		}

		base.OnClosing(e);
	}

	/// <inheritdoc/>
	protected override void OnClosed(EventArgs e)
	{
		this.dragger?.Cancel();
		this.model?.Stop();

		base.OnClosed(e);
	}

	/// <summary>
	/// Puts words on the buttons under a page, or says in their tips what their icons are for. The arrows that open a menu stay
	/// arrows.
	/// </summary>
	/// <param name="style">What is on them.</param>
	private void LabelButtons(PageButtonStyle style)
	{
		foreach (Button button in this.FindControl<Panel>("PageButtons")!.GetLogicalDescendants().OfType<Button>()) // In the window's own XAML
		{
			string? name = AutomationProperties.GetName(button);

			if (style == PageButtonStyle.Text && button.Classes.Contains("icon"))
			{
				button.Classes.Remove("icon");
				button.Content = name;
			}
			else
			{
				ToolTip.SetTip(button, name);
			}
		}
	}

	/// <summary>
	/// Shows a button's tip when the Tab key gets to it, as Avalonia does so only for the mouse, and an icon alone may not say
	/// enough.
	/// </summary>
	/// <param name="sender">The part of the window with the pages.</param>
	/// <param name="e">What has the keyboard now.</param>
	private static void PagesSide_GotFocus(object? sender, FocusChangedEventArgs e)
	{
		if (e.NavigationMethod == NavigationMethod.Tab && e.Source is Button button && ToolTip.GetTip(button) is not null)
		{
			ToolTip.SetIsOpen(button, true);
		}
	}

	/// <summary>
	/// Takes that tip away again.
	/// </summary>
	/// <param name="sender">The part of the window with the pages.</param>
	/// <param name="e">What had the keyboard.</param>
	private static void PagesSide_LostFocus(object? sender, FocusChangedEventArgs e)
	{
		if (e.Source is Button button)
		{
			ToolTip.SetIsOpen(button, false);
		}
	}

	/// <summary>
	/// Gives a button's command a key too, which its tip and a screen reader say.
	/// </summary>
	/// <param name="name">The button.</param>
	/// <param name="gesture">The key.</param>
	/// <param name="command">The command.</param>
	private void AddShortcut(string name, KeyGesture gesture, ICommand command)
	{
		Button button = this.FindControl<Button>(name)!; // In the window's own XAML
		string text = gesture.ToString("p", null);

		// Words say what it does already
		ToolTip.SetTip(button, ToolTip.GetTip(button) is string purpose ? ScanDialogStrings.FormatPageButtonTip(purpose, text) : text);
		AutomationProperties.SetAcceleratorKey(button, text);
		this.shortcuts.Add((gesture, command));
	}

	/// <summary>
	/// Lets Escape put a page or an edge that is dragged back, rather than cancel the dialog, and a key that is held do one thing only.
	/// Many buttons give the keyboard to another one, which that key would press too: it would scan, stop the scan, or give
	/// the app the pages that the user was cancelling. A menu takes the keyboard too, and gives it back.
	/// </summary>
	/// <param name="sender">The window, or an open menu.</param>
	/// <param name="e">The key.</param>
	private void Window_KeyDown(object? sender, KeyEventArgs e)
	{
		if (this.holding.IsRepeat(e.Key))
		{
			e.Handled = true;

			return;
		}

		if (e.Key == Key.Escape || (e.Key is Key.Enter or Key.Space && e.Source is Button or MenuItem))
		{
			this.holding.Start(e.Key);
		}

		if (e.Key == Key.Escape && this.dragger is { IsDragging: true } dragging)
		{
			dragging.Cancel();
			e.Handled = true;
		}
		else if (e.Key == Key.Escape && this.frame.IsDragging)
		{
			this.frame.Cancel();
			e.Handled = true;
		}
	}

	/// <summary>
	/// Lets the first press of an arrow key change a number. Avalonia's text box takes it where some of the text is
	/// selected, as it is once the keyboard gets there, only to select nothing.
	/// </summary>
	/// <param name="sender">The tools.</param>
	/// <param name="e">The key.</param>
	private static void ToolsBox_KeyDown(object? sender, KeyEventArgs e)
	{
		if (e.Key is Key.Up or Key.Down && e.KeyModifiers == KeyModifiers.None && e.Source is TextBox text)
		{
			text.ClearSelection();
		}
	}

	/// <summary>
	/// Notes that a key is let go of.
	/// </summary>
	/// <param name="sender">The window, or an open menu.</param>
	/// <param name="e">The key.</param>
	private void Window_KeyUp(object? sender, KeyEventArgs e)
	{
		this.holding.End(e.Key);
	}

	/// <summary>
	/// Forgets which key is held, as another window hears that it is let go of, and takes away a tip that would stay over that
	/// window.
	/// </summary>
	/// <param name="sender">The window.</param>
	/// <param name="e">Nothing.</param>
	private void Window_Deactivated(object? sender, EventArgs e)
	{
		this.holding.Clear();

		if (this.FocusManager?.GetFocusedElement() is Button button)
		{
			ToolTip.SetIsOpen(button, false);
		}
	}

	/// <summary>
	/// Makes room for what the menu is about to do, so that it is said again when it is the same as before, and follows its
	/// keys: a menu is a window of its own, so this one doesn't get them.
	/// </summary>
	/// <param name="sender">The menu.</param>
	/// <param name="e">Nothing.</param>
	private void Menu_Opened(object? sender, EventArgs e)
	{
		this.model?.ForgetStatus();

		// What shows the menu is made when it first opens, and used again after that
		if (sender is MenuFlyout menu
			&& menu.Items.OfType<MenuItem>().FirstOrDefault()?.Parent is MenuFlyoutPresenter shown
			&& this.followed.Add(shown))
		{
			shown.AddHandler(InputElement.KeyDownEvent, this.Window_KeyDown, RoutingStrategies.Tunnel);
			shown.AddHandler(InputElement.KeyUpEvent, this.Window_KeyUp, RoutingStrategies.Tunnel);
		}
	}

	/// <summary>
	/// Does what a key is for with the page chosen.
	/// </summary>
	/// <param name="sender">The part of the window with the pages.</param>
	/// <param name="e">The key.</param>
	private void PagesSide_KeyDown(object? sender, KeyEventArgs e)
	{
		foreach ((KeyGesture gesture, ICommand command) in this.shortcuts)
		{
			if (!gesture.Matches(e))
			{
				continue;
			}

			e.Handled = true;

			if (ReferenceEquals(command, this.delete.Command))
			{
				this.holding.Start(e.Key);
			}

			if (command.CanExecute(null))
			{
				command.Execute(null);
			}

			return;
		}
	}

	/// <summary>
	/// Follows the logic, for where the keyboard is.
	/// </summary>
	/// <param name="sender">The logic.</param>
	/// <param name="e">What changed.</param>
	private void Model_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (this.model is not ScanDialogModel current)
		{
			return;
		}

		switch (e.PropertyName)
		{
			case nameof(ScanDialogModel.IsAskingToDiscard):
				// Between two passes, the button that ends the dialog can't be used
				Dispatcher.UIThread.Post(() => (current.IsAskingToDiscard ? this.keep : current.IsBetweenPasses ? this.scan : this.done)
					.Focus(NavigationMethod.Directional));
				break;

			case nameof(ScanDialogModel.IsScanning):
				// The button that stopped the scan closes the dialog after it, and is no longer the one to be on
				bool wasStop = !current.IsScanning && ReferenceEquals(this.FocusManager?.GetFocusedElement(), this.cancel);
				Dispatcher.UIThread.Post(() => this.FocusButton(wasStop));
				break;

			case nameof(ScanDialogModel.Adjuster):
				Dispatcher.UIThread.Post(this.FocusTools);
				break;

			case nameof(ScanDialogModel.IsPreparing):
				// Likewise: it stopped making the pages
				bool wasStopping = !current.IsPreparing && ReferenceEquals(this.FocusManager?.GetFocusedElement(), this.cancel);
				Dispatcher.UIThread.Post(() => this.FocusAfterPreparing(wasStopping));
				break;

			case nameof(ScanDialogModel.TwoPass):
				Dispatcher.UIThread.Post(this.FocusDone);
				break;

			case nameof(ScanDialogModel.IsReading):
				Dispatcher.UIThread.Post(() => this.FocusButton());
				break;
		}
	}

	/// <summary>
	/// Shows the page now chosen in the list, and gives it the keyboard if that has gone with a page or a button.
	/// </summary>
	/// <param name="sender">The pages.</param>
	/// <param name="e">What changed.</param>
	private void Pages_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(PageList.Selected))
		{
			Dispatcher.UIThread.Post(this.FocusPage, DispatcherPriority.Background);
		}
	}

	/// <summary>
	/// Shows the page chosen in the list, and gives it the keyboard if nothing else has it.
	/// </summary>
	private void FocusPage()
	{
		if (this.model?.Pages.Selected is not PageItem page)
		{
			this.FocusButton();

			return;
		}

		// The list lets go of a page as it moves, and its binding doesn't choose it again, as the page is still the same
		this.pages.SetCurrentValue(SelectingItemsControl.SelectedItemProperty, page);
		this.pages.ScrollIntoView(page);

		if (this.HasLostFocus())
		{
			this.pages.UpdateLayout();
			this.pages.ContainerFromItem(page)?.Focus(NavigationMethod.Directional);
		}
	}

	/// <summary>
	/// Gives the keyboard to the button the user needs next, unless they have it somewhere already. The button that scans
	/// can't be used during a scan, and a screen reader would lose its place.
	/// </summary>
	/// <param name="isAlways">Whether to do so wherever they have it.</param>
	private void FocusButton(bool isAlways = false)
	{
		if (this.model is ScanDialogModel current && (isAlways || this.HasLostFocus()))
		{
			(current.IsScanning ? this.cancel : this.scan).Focus(NavigationMethod.Directional);
		}
	}

	/// <summary>
	/// Gives the keyboard to the button that ends the dialog once a stack is finished, if that has gone with the button
	/// that left out its backs.
	/// </summary>
	private void FocusDone()
	{
		if (this.model is { IsScanning: false, IsBetweenPasses: false, HasPages: true } && this.HasLostFocus())
		{
			this.done.Focus(NavigationMethod.Directional);
		}
	}

	/// <summary>
	/// Gives the keyboard to the tools once a page is adjusted, and back to the button that brought them.
	/// </summary>
	private void FocusTools()
	{
		if (this.model is { IsAdjusting: true })
		{
			// They have only just been shown
			this.UpdateLayout();
			this.cropLeft.Focus(NavigationMethod.Directional);
		}
		else if (this.model is { HasPages: true } && this.HasLostFocus())
		{
			this.adjust.Focus(NavigationMethod.Directional);
		}
	}

	/// <summary>
	/// Gives the keyboard to the button that stops, while the pages are made, and then back to the one that started it.
	/// </summary>
	/// <param name="isAlways">Whether to do so wherever the user has it.</param>
	private void FocusAfterPreparing(bool isAlways)
	{
		if (this.model is ScanDialogModel { HasPages: true, IsAskingToDiscard: false } current && (isAlways || this.HasLostFocus()))
		{
			(current.IsPreparing ? this.cancel : this.done).Focus(NavigationMethod.Directional);
		}
	}

	/// <summary>
	/// Says whether nothing has the keyboard that can use it. An open menu has it, though it isn't in this window.
	/// </summary>
	/// <returns>Whether nothing has.</returns>
	private bool HasLostFocus()
	{
		if (this.menus.Any(menu => menu.IsOpen))
		{
			return false;
		}

		return this.FocusManager?.GetFocusedElement() is not Control { IsEffectivelyEnabled: true, IsEffectivelyVisible: true } focused
			|| ReferenceEquals(focused, this)
			|| !this.IsVisualAncestorOf(focused);
	}

	/// <summary>
	/// Closes the window, as the logic is done.
	/// </summary>
	/// <param name="sender">The logic.</param>
	/// <param name="e">Nothing.</param>
	private void Model_CloseRequested(object? sender, EventArgs e)
	{
		this.isDone = true;
		this.Close();
	}
}
