using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Latiprimere.Designer.Resources;

namespace Latiprimere.Designer.Dialogs;

/// <summary>
/// Asks the user through Avalonia: files through the operating system's own dialogs, and changes not saved through
/// a small window of the app's own.
/// </summary>
/// <param name="owner">The window the dialogs belong to.</param>
internal sealed class AvaloniaDialogs(Window owner) : IDialogs
{
	/// <summary>The kinds of file offered: templates, then any file.</summary>
	private static readonly FilePickerFileType[] TemplateFiles =
	[
		new FilePickerFileType(AppStrings.FileTypeTemplate) { Patterns = ["*.lpdt"], MimeTypes = ["application/vnd.latiprimere.document-template+zip"] },
		new FilePickerFileType(AppStrings.FileTypeAll) { Patterns = ["*"] },
	];

	/// <summary>The kinds of file offered for a model description, then any file.</summary>
	private static readonly FilePickerFileType[] ModelFiles =
	[
		new FilePickerFileType(AppStrings.FileTypeModel) { Patterns = ["*.lpdm"], MimeTypes = ["application/json"] },
		new FilePickerFileType(AppStrings.FileTypeAll) { Patterns = ["*"] },
	];

	/// <summary>The kinds of file offered for sample data, then any file.</summary>
	private static readonly FilePickerFileType[] SampleFiles =
	[
		new FilePickerFileType(AppStrings.FileTypeSample) { Patterns = ["*.json"], MimeTypes = ["application/json"] },
		new FilePickerFileType(AppStrings.FileTypeAll) { Patterns = ["*"] },
	];

	/// <summary>The kinds of file offered to export: PDF.</summary>
	private static readonly FilePickerFileType[] PdfFiles =
	[
		new FilePickerFileType(AppStrings.FileTypePdf) { Patterns = ["*.pdf"], MimeTypes = ["application/pdf"] },
	];

	/// <inheritdoc/>
	public async Task<string?> PickPdfToSaveAsync(string suggestedName)
	{
		IStorageFile? file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
		{
			Title = AppStrings.ExportPdfTitle,
			SuggestedFileName = suggestedName,
			DefaultExtension = "pdf",
			FileTypeChoices = AvaloniaDialogs.PdfFiles,
			ShowOverwritePrompt = true,
		});

		return file?.TryGetLocalPath();
	}

	/// <inheritdoc/>
	public Task<Starters.Starter?> PickStarterAsync()
	{
		return new NewDocumentWindow().ShowDialog<Starters.Starter?>(owner);
	}

	/// <inheritdoc/>
	public Task<bool> ShowPrintAsync(Printing.PrintDialogViewModel viewModel)
	{
		return new Printing.PrintWindow(viewModel).ShowDialog<bool>(owner);
	}

	/// <inheritdoc/>
	public Task<string?> PickModelDescriptionAsync()
	{
		return this.PickAsync(AppStrings.OpenModelTitle, AvaloniaDialogs.ModelFiles);
	}

	/// <inheritdoc/>
	public Task<string?> PickSampleDataAsync()
	{
		return this.PickAsync(AppStrings.OpenSampleTitle, AvaloniaDialogs.SampleFiles);
	}

	/// <inheritdoc/>
	public async Task<string?> PickTemplateToOpenAsync()
	{
		IReadOnlyList<IStorageFile> files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
		{
			Title = AppStrings.OpenTitle,
			AllowMultiple = false,
			FileTypeFilter = AvaloniaDialogs.TemplateFiles,
		});

		return files.Count == 0 ? null : files[0].TryGetLocalPath();
	}

	/// <inheritdoc/>
	public async Task<string?> PickTemplateToSaveAsync(string suggestedName)
	{
		IStorageFile? file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
		{
			Title = AppStrings.SaveTitle,
			SuggestedFileName = suggestedName,
			DefaultExtension = "lpdt",
			FileTypeChoices = AvaloniaDialogs.TemplateFiles,
			ShowOverwritePrompt = true,
		});

		return file?.TryGetLocalPath();
	}

	/// <summary>
	/// Asks for a file to open.
	/// </summary>
	/// <param name="title">The dialog's title.</param>
	/// <param name="types">The kinds of file offered.</param>
	/// <returns>Its path, or <see langword="null"/> if the user cancelled.</returns>
	private async Task<string?> PickAsync(string title, IReadOnlyList<FilePickerFileType> types)
	{
		IReadOnlyList<IStorageFile> files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
		{
			Title = title,
			AllowMultiple = false,
			FileTypeFilter = types,
		});

		return files.Count == 0 ? null : files[0].TryGetLocalPath();
	}

	/// <inheritdoc/>
	public Task<UnsavedChoice> AskToSaveAsync(string documentName)
	{
		return new UnsavedChangesWindow(documentName).ShowDialog<UnsavedChoice>(owner);
	}
}
