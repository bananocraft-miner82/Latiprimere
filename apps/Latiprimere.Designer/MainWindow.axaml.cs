using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Latiprimere.Designer.Settings;
using Latiprimere.Documents.Designer;

namespace Latiprimere.Designer;

/// <summary>
/// The main window: a menu, a toolbar, and the designer. Closing it asks first about changes not saved.
/// </summary>
public sealed partial class MainWindow : Window
{
	/// <summary>Whether the user has already been asked about changes not saved, so the window may close.</summary>
	private bool closeConfirmed;

	/// <summary>Where the app's settings are kept, or <see langword="null"/> when they aren't remembered.</summary>
	private string? settingsPath;

	/// <summary>What had the focus in the designer before a toolbar was given it, to go back to.</summary>
	private InputElement? beforeToolbars;

	/// <summary>
	/// Initialises a new instance of the <see cref="MainWindow"/> class.
	/// </summary>
	public MainWindow()
	{
		this.InitializeComponent();
		this.Designer = new DesignerSurface(this.DesignerControl);
		ToolbarNavigation.Attach(this.FileToolbar);

		// Used by the designer or not, as what it did says where the focus was
		this.AddHandler(InputElement.KeyDownEvent, this.OnToolbarKeyDown, RoutingStrategies.Bubble, handledEventsToo: true);
	}

	/// <summary>Gets the designer, as the view model uses it.</summary>
	internal IDesignerSurface Designer { get; }

	/// <summary>
	/// Shows the designer as the settings in a file say, such as the toolbox as icons only, and writes them there
	/// again when the window closes.
	/// </summary>
	/// <param name="path">The settings file.</param>
	internal void RememberSettingsIn(string path)
	{
		ArgumentNullException.ThrowIfNull(path);

		this.settingsPath = path;
		this.DesignerControl.IsToolboxCompact = AppSettings.Load(path).IsToolboxCompact;
	}

	/// <inheritdoc/>
	protected override void OnClosed(EventArgs e)
	{
		base.OnClosed(e);

		if (this.settingsPath is string path)
		{
			new AppSettings { IsToolboxCompact = this.DesignerControl.IsToolboxCompact }.Save(path);
		}
	}

	/// <inheritdoc/>
	protected override void OnClosing(WindowClosingEventArgs e)
	{
		base.OnClosing(e);

		if (this.closeConfirmed || this.DataContext is not MainWindowViewModel viewModel || !this.Designer.IsModified)
		{
			return;
		}

		// Asking takes a dialog, which can't be awaited here: stay open, ask, then close again if the user agrees
		e.Cancel = true;
		_ = this.CloseIfConfirmedAsync(viewModel);
	}

	private async Task CloseIfConfirmedAsync(MainWindowViewModel viewModel)
	{
		if (await viewModel.ConfirmCloseAsync())
		{
			this.closeConfirmed = true;
			this.Close();
		}
	}

	/// <summary>
	/// Goes from what's designed to the designer's toolbar, which the designer does, then to this one, then back, with
	/// F6; Esc goes back too.
	/// </summary>
	/// <param name="sender">The window.</param>
	/// <param name="e">The key.</param>
	private void OnToolbarKeyDown(object? sender, KeyEventArgs e)
	{
		if (e.KeyModifiers != KeyModifiers.None || e.Key is not (Key.F6 or Key.Escape) || e.Source is not InputElement from)
		{
			return;
		}

		if (this.FileToolbar.IsVisualAncestorOf(from))
		{
			if (this.beforeToolbars is not InputElement before || !this.IsVisualAncestorOf(before) || !before.Focus(NavigationMethod.Tab))
			{
				this.DesignerControl.GetVisualDescendants().OfType<TreeViewItem>().FirstOrDefault()?.Focus(NavigationMethod.Tab);
			}

			e.Handled = true;
		}
		else if (e.Key == Key.F6 && e.Handled)
		{
			this.beforeToolbars = from;
		}
		else if (e.Key == Key.F6)
		{
			e.Handled = ToolbarNavigation.Focus(this.FileToolbar);
		}
	}

	private void OnExit(object? sender, RoutedEventArgs e)
	{
		this.Close();
	}
}
