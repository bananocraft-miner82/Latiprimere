using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Latiprimere.Designer.Printing;

/// <summary>
/// The print dialog's window: it finds the printers as it opens, and closes once the job is sent.
/// </summary>
public sealed partial class PrintWindow : Window
{
	/// <summary>
	/// Initialises a new instance of the <see cref="PrintWindow"/> class.
	/// </summary>
	public PrintWindow()
	{
		this.InitializeComponent();
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="PrintWindow"/> class, for a document.
	/// </summary>
	/// <param name="viewModel">The dialog's view model.</param>
	internal PrintWindow(PrintDialogViewModel viewModel)
		: this()
	{
		ArgumentNullException.ThrowIfNull(viewModel);

		this.DataContext = viewModel;
		viewModel.PropertyChanged += this.OnViewModelChanged;
		this.Opened += async (sender, e) => await viewModel.LoadAsync(CancellationToken.None);
	}

	/// <summary>
	/// Closes once the job is sent.
	/// </summary>
	/// <param name="sender">The view model.</param>
	/// <param name="e">What changed.</param>
	private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(PrintDialogViewModel.IsPrinted) && sender is PrintDialogViewModel { IsPrinted: true })
		{
			this.Close(true);
		}
	}

	/// <summary>
	/// Closes without printing.
	/// </summary>
	/// <param name="sender">The button.</param>
	/// <param name="e">Nothing.</param>
	private void OnCancel(object? sender, RoutedEventArgs e)
	{
		this.Close(false);
	}
}
