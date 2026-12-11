using Avalonia.Platform.Storage;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.Presentation;

/// <summary>
/// Asks for files through Avalonia's storage provider, which uses each operating system's own dialogs.
/// </summary>
internal sealed class AvaloniaFileDialogs : IFileDialogs
{
	/// <summary>The kinds of file the demo prints, for the open dialog's filter.</summary>
	private static readonly FilePickerFileType[] PrintableFiles =
	[
		new FilePickerFileType(DemoStrings.FileTypePrintable) { Patterns = ["*.pdf", "*.jpg", "*.jpeg", "*.png", "*.txt", "*.zpl", "*.prn", "*.bin", "*.lpdt"] },
		new FilePickerFileType(DemoStrings.FileTypeAll) { Patterns = ["*"] },
	];

	/// <inheritdoc/>
	public async Task<string?> PickFileToPrintAsync()
	{
		IStorageProvider? storage = MainWindowTopLevel.Get()?.StorageProvider;

		if (storage == null)
		{
			return null;
		}

		IReadOnlyList<IStorageFile> files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
		{
			Title = DemoStrings.PickFileTitle,
			AllowMultiple = false,
			FileTypeFilter = AvaloniaFileDialogs.PrintableFiles,
		});

		return files.Count == 0 ? null : files[0].TryGetLocalPath();
	}

	/// <inheritdoc/>
	public async Task<string?> PickOutputFileAsync(string suggestedName)
	{
		IStorageProvider? storage = MainWindowTopLevel.Get()?.StorageProvider;

		if (storage == null)
		{
			return null;
		}

		IStorageFile? file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
		{
			Title = DemoStrings.PickOutputFileTitle,
			SuggestedFileName = suggestedName,
			ShowOverwritePrompt = true,
		});

		return file?.TryGetLocalPath();
	}

	/// <inheritdoc/>
	public async Task<string?> PickTemplateDataAsync()
	{
		IStorageProvider? storage = MainWindowTopLevel.Get()?.StorageProvider;

		if (storage == null)
		{
			return null;
		}

		IReadOnlyList<IStorageFile> files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
		{
			Title = DemoStrings.PickTemplateDataTitle,
			AllowMultiple = false,
			FileTypeFilter = [new FilePickerFileType(DemoStrings.FileTypeJson) { Patterns = ["*.json"] }, new FilePickerFileType(DemoStrings.FileTypeAll) { Patterns = ["*"] }],
		});

		return files.Count == 0 ? null : files[0].TryGetLocalPath();
	}

	/// <inheritdoc/>
	public async Task<string?> PickTemplateSaveFileAsync(string suggestedName)
	{
		IStorageProvider? storage = MainWindowTopLevel.Get()?.StorageProvider;

		if (storage == null)
		{
			return null;
		}

		IStorageFile? file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
		{
			Title = DemoStrings.SaveTemplateTitle,
			SuggestedFileName = suggestedName,
			DefaultExtension = "lpdt",
			FileTypeChoices = [new FilePickerFileType(DemoStrings.FileTypeTemplate) { Patterns = ["*.lpdt"] }],
			ShowOverwritePrompt = true,
		});

		return file?.TryGetLocalPath();
	}
}
