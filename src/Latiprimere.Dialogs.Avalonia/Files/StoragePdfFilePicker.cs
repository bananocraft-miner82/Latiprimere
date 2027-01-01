using Avalonia.Platform.Storage;
using Latiprimere.Dialogs.Avalonia.Printing;
using Latiprimere.Dialogs.Avalonia.Resources;

namespace Latiprimere.Dialogs.Avalonia.Files;

/// <summary>
/// The system's save window, as Avalonia opens it (ADR 0098, D4).
/// </summary>
/// <param name="storage">The dialog window's storage.</param>
/// <param name="completesNames">Whether the system adds the extension to a name typed without one before it asks about
/// replacing a file. On Linux it doesn't: Avalonia would add it afterwards, and a file would be replaced unasked. So it is
/// added here, where it can be checked.</param>
internal sealed class StoragePdfFilePicker(IStorageProvider storage, bool completesNames) : IPdfFilePicker
{
	/// <summary>A PDF's extension.</summary>
	private const string Extension = "pdf";

	/// <inheritdoc/>
	public bool CanPick
	{
		get
		{
			return storage.CanSave;
		}
	}

	/// <inheritdoc/>
	public async Task<IPdfFile?> PickAsync(string suggestedName)
	{
		IStorageFile? file = await this.AskAsync(DialogStrings.SaveTitle, suggestedName, null).ConfigureAwait(true);

		while (file is not null && !completesNames && !Path.HasExtension(file.Name) && file.TryGetLocalPath() is string typed)
		{
			string path = Path.ChangeExtension(typed, StoragePdfFilePicker.Extension);

			if (!File.Exists(path))
			{
				return new LocalPdfFile(path);
			}

			// With its whole name there, the system asks about replacing it
			string name = Path.GetFileName(path);
			IStorageFolder? folder = await file.GetParentAsync().ConfigureAwait(true);
			file = await this.AskAsync(DialogStrings.FormatSaveTitleExists(name), name, folder).ConfigureAwait(true);
		}

		return file is null ? null : new StoragePdfFile(file);
	}

	/// <summary>
	/// Opens the save window once.
	/// </summary>
	/// <param name="title">Its title.</param>
	/// <param name="name">The file name to start from.</param>
	/// <param name="folder">The folder to start in, or <see langword="null"/> for the system's choice.</param>
	/// <returns>The file, or <see langword="null"/> if the user cancelled.</returns>
	private Task<IStorageFile?> AskAsync(string title, string name, IStorageFolder? folder)
	{
		return storage.SaveFilePickerAsync(new FilePickerSaveOptions
		{
			Title = title,
			SuggestedFileName = name,
			SuggestedStartLocation = folder,
			ShowOverwritePrompt = true,

			// Avalonia adds an extension from either of these
			DefaultExtension = completesNames ? StoragePdfFilePicker.Extension : null,
			FileTypeChoices =
			[
				new FilePickerFileType(DialogStrings.PdfFiles)
				{
					Patterns = completesNames ? ["*.pdf"] : null,
					MimeTypes = ["application/pdf"],
					AppleUniformTypeIdentifiers = ["com.adobe.pdf"]
				}
			]
		});
	}
}
