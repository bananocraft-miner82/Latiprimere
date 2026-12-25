using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.ViewModels;

namespace Latiprimere.Documents.Designer;

/// <summary>
/// TrueType and OpenType fonts' files, as <b>Add font from file…</b> asks for (ADR 0089, D10), with the system's own
/// file picker, through Avalonia.
/// </summary>
internal static class FontFiles
{
	/// <summary>The kinds of file offered.</summary>
	private static readonly FilePickerFileType[] Types =
	[
		new FilePickerFileType(DesignerStrings.FontFileTypes) { Patterns = ["*.ttf", "*.otf", "*.ttc", "*.otc"], MimeTypes = ["font/ttf", "font/otf", "font/collection"] },
	];

	/// <summary>
	/// Makes the picker that asks with the system's own file picker.
	/// </summary>
	/// <param name="owner">The control whose window it opens over.</param>
	/// <returns>The picker.</returns>
	public static IFontPicker PickerFor(Visual owner)
	{
		return new Picker(owner);
	}

	/// <summary>
	/// Asks for a font with the system's own file picker, from the window a control is in.
	/// </summary>
	/// <param name="owner">The control.</param>
	private sealed class Picker(Visual owner) : IFontPicker
	{
		/// <inheritdoc/>
		public async Task<PickedFile?> PickAsync()
		{
			if (TopLevel.GetTopLevel(owner) is not TopLevel top)
			{
				return null;
			}

			IReadOnlyList<IStorageFile> files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
			{
				Title          = DesignerStrings.FontPickerTitle,
				AllowMultiple  = false,
				FileTypeFilter = FontFiles.Types
			}).ConfigureAwait(true);

			// A font's file may hold as much as a picture's
			return files.Count == 0 ? null : new PickedFile(files[0].Name, await ImageFiles.ReadAsync(files[0]).ConfigureAwait(true));
		}
	}
}
