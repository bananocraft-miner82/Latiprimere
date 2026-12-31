using Latiprimere.Scanning.Dialogs.Avalonia.Resources;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Pages;

/// <summary>
/// Reads a page from the scanner into memory, no further than there is room for, and checks it before anything decodes it
/// (ADR 0099, D5 and D9).
/// </summary>
internal static class PageReader
{
	/// <summary>How many bytes are read at a time.</summary>
	private const int BufferSize = 64 * 1024;

	/// <summary>
	/// Reads a page.
	/// </summary>
	/// <param name="document">The page, as the scanner sends it.</param>
	/// <param name="resolution">The resolution the scan was settled on, or <see langword="null"/>.</param>
	/// <param name="room">How many bytes there is room for.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The page, or <see langword="null"/> if it doesn't fit.</returns>
	/// <exception cref="ScanException">The scanner stopped sending it, or it isn't an image that can be used.</exception>
	public static async Task<PageItem?> ReadAsync(ScannedDocument document, int? resolution, long room, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(document);

		if (document.Format != ScanFormat.Jpeg)
		{
			throw new ScanException(ScanDialogStrings.PageNotJpeg);
		}

		using MemoryStream page = new MemoryStream();
		byte[] buffer = new byte[PageReader.BufferSize];
		int read;

		while ((read = await document.Content.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
		{
			if (page.Length + read > room)
			{
				return null;
			}

			page.Write(buffer, 0, read);
		}

		byte[] jpeg = page.ToArray();

		try
		{
			// Only its header: one with an absurd size is refused here, and never decoded
			PageImage image = JpegReader.Read(jpeg);

			return new PageItem(jpeg, resolution, image.Width, image.Height, image.Orientation, image.HasSeveralScans)
			{
				Dpi = image.GetResolution(resolution, ScanOptions.PreferredResolution)
			};
		}
		catch (PrintException exception)
		{
			throw new ScanException(ScanDialogStrings.FormatPageUnusable(document.Number), exception);
		}
	}
}
