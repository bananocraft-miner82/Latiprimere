using Avalonia;
using Avalonia.Media.Imaging;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;
using Latiprimere.Scanning.Dialogs.Avalonia.Resources;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Views;

/// <summary>
/// Makes a page again with Avalonia's own JPEG decoder and encoder (ADR 0103, D4 to D6).
/// </summary>
internal sealed class PageMaker : IPageMaker
{
	/// <summary>How closely the new JPEG follows its pixels, of 100. More only makes it larger.</summary>
	private const int Quality = 90;

	/// <inheritdoc/>
	public Task<byte[]> MakeAsync(byte[] jpeg, int? resolution, PageAdjustments adjustments, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(jpeg);
		ArgumentNullException.ThrowIfNull(adjustments);

		return Task.Run
		(
			() =>
			{
				try
				{
					return PageMaker.Make(jpeg, resolution, adjustments, cancellationToken);
				}
				catch (Exception exception) when (exception is not (OperationCanceledException or ScanException))
				{
					// Whatever the decoder makes of a damaged page, or there is no memory for it
					throw new ScanException(ScanDialogStrings.PageNotAdjusted, exception);
				}
			},
			cancellationToken
		);
	}

	/// <summary>
	/// Makes a page again.
	/// </summary>
	/// <param name="jpeg">The page.</param>
	/// <param name="resolution">Its resolution, or <see langword="null"/>.</param>
	/// <param name="adjustments">What is done to it.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The new JPEG.</returns>
	/// <exception cref="ScanException">It has too many pixels, or nothing is left of it.</exception>
	private static byte[] Make(byte[] jpeg, int? resolution, PageAdjustments adjustments, CancellationToken cancellationToken)
	{
		// By its header, before anything decodes it
		PageImage image = JpegReader.Read(jpeg);
		(double dpiX, double dpiY) = image.GetResolution(resolution, ScanOptions.PreferredResolution);

		if (!PageItem.IsAdjustable(image.Width, image.Height)
			|| AdjustedPage.Create(image.Width, image.Height, image.Orientation, dpiX, dpiY, adjustments) is not AdjustedPage page)
		{
			throw new ScanException(ScanDialogStrings.PageNotAdjusted);
		}

		// The scanned pixels are let go of before the new ones are saved, which takes memory too
		using WriteableBitmap made = PageMaker.Draw(jpeg, image, page, cancellationToken);
		cancellationToken.ThrowIfCancellationRequested();
		using MemoryStream file = new MemoryStream();
		made.Save(file, new JpegBitmapEncoderOptions { Quality = PageMaker.Quality });

		return JpegDensity.Set(file.ToArray(), page.DpiX, page.DpiY);
	}

	/// <summary>
	/// Decodes a page to pixels of 32 bits.
	/// </summary>
	/// <param name="jpeg">The page.</param>
	/// <returns>Its pixels, as stored.</returns>
	private static WriteableBitmap Decode(byte[] jpeg)
	{
		using MemoryStream file = new MemoryStream(jpeg, writable: false);
		WriteableBitmap decoded = WriteableBitmap.Decode(file);

		if (PagePixels.IsFit(decoded))
		{
			return decoded;
		}

		using (decoded)
		{
			return PagePixels.Copy(decoded);
		}
	}

	/// <summary>
	/// Decodes a page and makes the new one's pixels from it.
	/// </summary>
	/// <param name="jpeg">The page.</param>
	/// <param name="image">What its header says.</param>
	/// <param name="page">The new page.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The new page's pixels.</returns>
	/// <exception cref="InvalidDataException">The decoder made something else of it than its header says.</exception>
	private static WriteableBitmap Draw(byte[] jpeg, PageImage image, AdjustedPage page, CancellationToken cancellationToken)
	{
		using WriteableBitmap scanned = PageMaker.Decode(jpeg);

		if (scanned.PixelSize != new PixelSize(image.Width, image.Height))
		{
			throw new InvalidDataException();
		}

		cancellationToken.ThrowIfCancellationRequested();

		return PagePixels.Adjust(scanned, page, cancellationToken);
	}
}
