using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.ViewModels;

namespace Latiprimere.Documents.Designer;

/// <summary>
/// PNG and JPEG files, as <b>Choose image…</b> asks for and the pages take dropped (ADR 0081, D7 as amended on
/// 2026-12-20). The system's own file picker and storage are used, through Avalonia, which stays Native AOT safe.
/// </summary>
internal static class ImageFiles
{
	/// <summary>The most a picture's file can hold, so a huge one isn't read into memory: 64 MiB.</summary>
	private const long MostBytes = 64L * 1024 * 1024;

	/// <summary>The kinds of file offered.</summary>
	private static readonly FilePickerFileType[] Types =
	[
		new FilePickerFileType(DesignerStrings.ImageFileTypes) { Patterns = ["*.png", "*.jpg", "*.jpeg"], MimeTypes = ["image/png", "image/jpeg"] },
	];

	/// <summary>
	/// Gets whether a file's name says it's a PNG or a JPEG.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>Whether it does.</returns>
	public static bool IsImage(string name)
	{
		ArgumentNullException.ThrowIfNull(name);

		string extension = Path.GetExtension(name);

		return extension.Equals(".png", StringComparison.OrdinalIgnoreCase)
			|| extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
			|| extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Reads a file's bytes, up to the most a picture's can hold.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <returns>Its bytes, or <see langword="null"/> when it holds more.</returns>
	public static async Task<byte[]?> ReadAsync(IStorageFile file)
	{
		ArgumentNullException.ThrowIfNull(file);

		Stream stream = await file.OpenReadAsync().ConfigureAwait(true);
		await using System.Runtime.CompilerServices.ConfiguredAsyncDisposable disposing = stream.ConfigureAwait(true);
		using MemoryStream bytes = new MemoryStream();
		byte[] buffer = new byte[81920];
		int read;

		while ((read = await stream.ReadAsync(buffer).ConfigureAwait(true)) > 0)
		{
			if (bytes.Length + read > ImageFiles.MostBytes)
			{
				return null;
			}

			bytes.Write(buffer, 0, read);
		}

		return bytes.ToArray();
	}

	/// <summary>
	/// Asks for a picture with the system's own file picker, from the window a control is in.
	/// </summary>
	/// <param name="owner">The control.</param>
	private sealed class Picker(Visual owner) : IImagePicker
	{
		/// <inheritdoc/>
		public async Task<byte[]?> PickAsync()
		{
			if (TopLevel.GetTopLevel(owner) is not TopLevel top)
			{
				return null;
			}

			IReadOnlyList<IStorageFile> files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
			{
				Title          = DesignerStrings.ImagePickerTitle,
				AllowMultiple  = false,
				FileTypeFilter = ImageFiles.Types,
			}).ConfigureAwait(true);

			return files.Count == 0 ? null : await ImageFiles.ReadAsync(files[0]).ConfigureAwait(true);
		}
	}

	/// <summary>
	/// Makes the picker that asks with the system's own file picker.
	/// </summary>
	/// <param name="owner">The control whose window it opens over.</param>
	/// <returns>The picker.</returns>
	public static IImagePicker PickerFor(Visual owner)
	{
		return new Picker(owner);
	}
}
