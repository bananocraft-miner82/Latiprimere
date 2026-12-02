using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Latiprimere.Demo.ViewModels.Printers;

namespace Latiprimere.Demo.Views;

/// <summary>
/// The Print tab: the document, the options, the preview, and printing. A file dropped on the Content column is
/// chosen as the document.
/// </summary>
public sealed partial class PrintTabView : UserControl
{
	/// <summary>
	/// Initialises a new instance of the <see cref="PrintTabView"/> class.
	/// </summary>
	public PrintTabView()
	{
		this.InitializeComponent();

		ScrollViewer column = this.FindControl<ScrollViewer>("ContentColumn")!;

		column.AddHandler(DragDrop.DragOverEvent, PrintTabView.OnDragOver);
		column.AddHandler(DragDrop.DropEvent, this.OnDrop);
	}

	/// <summary>
	/// Shows a drop is welcome when files are dragged over.
	/// </summary>
	/// <param name="sender">The column.</param>
	/// <param name="e">The drag.</param>
	private static void OnDragOver(object? sender, DragEventArgs e)
	{
		e.DragEffects = e.DataTransfer.TryGetFiles() is { Length: > 0 } ? DragDropEffects.Copy : DragDropEffects.None;
	}

	/// <summary>
	/// Chooses the first file dropped as the document.
	/// </summary>
	/// <param name="sender">The column.</param>
	/// <param name="e">The drop.</param>
	private void OnDrop(object? sender, DragEventArgs e)
	{
		if (this.DataContext is PrintTabViewModel tab
			&& e.DataTransfer.TryGetFiles() is { Length: > 0 } files
			&& files[0].TryGetLocalPath() is string path)
		{
			tab.Content.SetFile(path);
		}
	}
}
