using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer;

/// <content>
/// The model panel's buttons, which open a model description and sample data with the system's own file picker (ADR
/// 0081, VD-8 step 6).
/// </content>
public partial class DocumentDesigner
{
	/// <summary>
	/// Asks for a model description, and designs for the model it describes.
	/// </summary>
	/// <param name="sender">The button.</param>
	/// <param name="e">The click.</param>
	private void OnOpenDescription(object? sender, RoutedEventArgs e)
	{
		_ = this.OpenIntoModelAsync(DesignerStrings.ModelPickerTitle, DesignerStrings.ModelFileType, "*.lpdm", this.ViewModel.OpenModelDescription);
	}

	/// <summary>
	/// Asks for sample data, and fills the pages with it.
	/// </summary>
	/// <param name="sender">The button.</param>
	/// <param name="e">The click.</param>
	private void OnOpenSample(object? sender, RoutedEventArgs e)
	{
		_ = this.OpenIntoModelAsync(DesignerStrings.SamplePickerTitle, DesignerStrings.SampleFileType, "*.json", this.ViewModel.OpenSampleData);
	}

	/// <summary>
	/// Asks for a file and reads it, saying why when it can't be read.
	/// </summary>
	/// <param name="title">The picker's title.</param>
	/// <param name="type">The kind of file's name.</param>
	/// <param name="pattern">Its files' names.</param>
	/// <param name="read">Reads it.</param>
	/// <returns>A task for it.</returns>
	private async Task OpenIntoModelAsync(string title, string type, string pattern, Action<Stream, string?> read)
	{
		try
		{
			if (TopLevel.GetTopLevel(this) is not TopLevel top)
			{
				return;
			}

			IReadOnlyList<IStorageFile> files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
			{
				Title          = title,
				AllowMultiple  = false,
				FileTypeFilter = [new FilePickerFileType(type) { Patterns = [pattern] }],
			}).ConfigureAwait(true);

			if (files.Count > 0)
			{
				using Stream stream = await files[0].OpenReadAsync().ConfigureAwait(true);
				read(stream, files[0].Name);
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
		{
			this.ViewModel.Refuse(DesignerStrings.FormatModelUnreadable(exception.Message));
		}
	}
}
