using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Latiprimere.Designer.Resources;

namespace Latiprimere.Designer.Dialogs;

/// <summary>
/// Asks whether to save changes before the document is closed.
/// </summary>
public sealed partial class UnsavedChangesWindow : Window
{
	/// <summary>
	/// Initialises a new instance of the <see cref="UnsavedChangesWindow"/> class. The XAML previewer creates it this
	/// way.
	/// </summary>
	public UnsavedChangesWindow()
		: this(AppStrings.Untitled)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="UnsavedChangesWindow"/> class.
	/// </summary>
	/// <param name="documentName">The document's name.</param>
	public UnsavedChangesWindow(string documentName)
	{
		this.InitializeComponent();
		this.MessageText.Text = string.Format(CultureInfo.CurrentCulture, AppStrings.UnsavedMessage, documentName);
	}

	private void OnSave(object? sender, RoutedEventArgs e)
	{
		this.Close(UnsavedChoice.Save);
	}

	private void OnDiscard(object? sender, RoutedEventArgs e)
	{
		this.Close(UnsavedChoice.Discard);
	}

	private void OnCancel(object? sender, RoutedEventArgs e)
	{
		this.Close(UnsavedChoice.Cancel);
	}
}
