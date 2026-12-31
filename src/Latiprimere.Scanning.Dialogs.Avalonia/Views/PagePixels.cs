using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Views;

/// <summary>
/// Adjusts Avalonia's pictures of a page, for the page the app gets and for the smaller one on the screen alike, so what the
/// user sees is what they get (ADR 0103, D6).
/// </summary>
internal static class PagePixels
{
	/// <summary>
	/// Makes a row of a picture.
	/// </summary>
	/// <param name="y">Which, from 0 at the top.</param>
	/// <param name="stored">The pixels it is made from.</param>
	/// <param name="stride">How many there are from one row of those to the next.</param>
	/// <param name="row">Takes the row.</param>
	private delegate void RowFiller(int y, ReadOnlySpan<uint> stored, int stride, Span<uint> row);

	/// <summary>How many bytes a pixel has to have.</summary>
	private const int PixelSize = sizeof(uint);

	/// <summary>The resolution Avalonia draws at, which a JPEG it saves doesn't keep.</summary>
	private static readonly Vector ScreenDpi = new Vector(96, 96);

	/// <summary>
	/// Says whether a picture has pixels of 32 bits, which a grey one doesn't.
	/// </summary>
	/// <param name="picture">The picture.</param>
	/// <returns>Whether it has.</returns>
	public static bool IsFit(Bitmap picture)
	{
		ArgumentNullException.ThrowIfNull(picture);

		return picture.Format?.BitsPerPixel == PagePixels.PixelSize * 8;
	}

	/// <summary>
	/// Copies a picture to one with pixels of 32 bits. A grey one has 8 bits a pixel, which Avalonia has no name for, but
	/// does convert.
	/// </summary>
	/// <param name="picture">The picture.</param>
	/// <returns>The copy.</returns>
	public static WriteableBitmap Copy(Bitmap picture)
	{
		ArgumentNullException.ThrowIfNull(picture);

		WriteableBitmap copy = new WriteableBitmap(picture.PixelSize, PagePixels.ScreenDpi, PixelFormat.Bgra8888, AlphaFormat.Opaque);

		try
		{
			using ILockedFramebuffer to = copy.Lock();
			picture.CopyPixels(to);

			return copy;
		}
		catch
		{
			copy.Dispose();

			throw;
		}
	}

	/// <summary>
	/// Makes the pixels of an adjusted page.
	/// </summary>
	/// <param name="scanned">The page as stored, with pixels of 32 bits.</param>
	/// <param name="page">What to make of it. It has to be worked out for a picture of that size.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The adjusted page.</returns>
	public static WriteableBitmap Adjust(WriteableBitmap scanned, AdjustedPage page, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(page);

		return PagePixels.Make(scanned, new PixelSize(page.Width, page.Height), page.FillRow, cancellationToken);
	}

	/// <summary>
	/// Makes a smaller picture of a page with its shades changed.
	/// </summary>
	/// <param name="scanned">The page as stored, with pixels of 32 bits.</param>
	/// <param name="size">How large to make it, which is no larger.</param>
	/// <param name="adjustments">What is done to it, of which only the brightness and contrast are used.</param>
	/// <returns>The picture, stored the same way.</returns>
	public static WriteableBitmap Shrink(WriteableBitmap scanned, PixelSize size, PageAdjustments adjustments)
	{
		ArgumentNullException.ThrowIfNull(scanned);

		ShrunkPage page = new ShrunkPage(scanned.PixelSize.Width, scanned.PixelSize.Height, size.Width, size.Height, adjustments);

		return PagePixels.Make(scanned, size, page.FillRow, CancellationToken.None);
	}

	/// <summary>
	/// Makes a picture from another, several rows at a time.
	/// </summary>
	/// <param name="scanned">The other, with pixels of 32 bits.</param>
	/// <param name="size">How large it is.</param>
	/// <param name="fill">Makes a row.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The picture.</returns>
	private static WriteableBitmap Make(WriteableBitmap scanned, PixelSize size, RowFiller fill, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(scanned);

		using ILockedFramebuffer from = scanned.Lock();
		WriteableBitmap made = new WriteableBitmap(size, PagePixels.ScreenDpi, from.Format, AlphaFormat.Opaque);

		try
		{
			using ILockedFramebuffer to = made.Lock();
			(nint source, int sourceBytes) = (from.Address, from.RowBytes);
			(nint target, int targetBytes) = (to.Address, to.RowBytes);
			int sourceLength = (int)(((long)sourceBytes * (from.Size.Height - 1) / PagePixels.PixelSize) + from.Size.Width);

			Parallel.For
			(
				0,
				size.Height,
				new ParallelOptions { CancellationToken = cancellationToken },
				y =>
				{
					// Both stay locked until every row is made
					unsafe
					{
						fill
						(
							y,
							new ReadOnlySpan<uint>((void*)source, sourceLength),
							sourceBytes / PagePixels.PixelSize,
							new Span<uint>((void*)(target + ((nint)y * targetBytes)), size.Width)
						);
					}
				}
			);

			return made;
		}
		catch
		{
			made.Dispose();

			throw;
		}
	}
}
