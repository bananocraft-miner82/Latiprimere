using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Latiprimere.Designer;

/// <summary>
/// The main window: a menu, and the designer. Closing it asks first about changes not saved.
/// </summary>
public sealed partial class MainWindow : Window
{
	/// <summary>Whether the user has already been asked about changes not saved, so the window may close.</summary>
	private bool closeConfirmed;

	/// <summary>
	/// Initialises a new instance of the <see cref="MainWindow"/> class.
	/// </summary>
	public MainWindow()
	{
		this.InitializeComponent();
		this.Designer = new DesignerSurface(this.DesignerControl);
	}

	/// <summary>Gets the designer, as the view model uses it.</summary>
	internal IDesignerSurface Designer { get; }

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

	private void OnExit(object? sender, RoutedEventArgs e)
	{
		this.Close();
	}
}
