namespace Latiprimere;

/// <summary>
/// An image read from a JPEG or PNG, ready to be placed on a page: its size as stored, the resolution and
/// orientation it gives, and its samples as a PDF image.
/// </summary>
internal sealed record PageImage
{
	/// <summary>Gets the width as stored, in pixels.</summary>
	public required int Width { get; init; }

	/// <summary>Gets the height as stored, in pixels.</summary>
	public required int Height { get; init; }

	/// <summary>Gets the horizontal resolution as stored, in dots per inch, or <see langword="null"/> if not given.</summary>
	public double? DpiX { get; init; }

	/// <summary>Gets the vertical resolution as stored, in dots per inch, or <see langword="null"/> if not given.</summary>
	public double? DpiY { get; init; }

	/// <summary>Gets how the stored image is turned or mirrored for showing, 1 to 8 as EXIF numbers them.</summary>
	public int Orientation { get; init; } = 1;

	/// <summary>
	/// Gets a value indicating whether it is a JPEG stored in several scans, as a progressive one is. Whoever decodes it
	/// holds all of it in memory, however small it is to be shown.
	/// </summary>
	public bool HasSeveralScans { get; init; }

	/// <summary>Gets the samples, as an image the PDF writer draws.</summary>
	public required PdfImage Image { get; init; }

	/// <summary>
	/// Gives the resolution to go by, as many devices leave a wrong one in their files, or none.
	/// </summary>
	/// <param name="known">The one it is known to have, or <see langword="null"/>.</param>
	/// <param name="usual">The one to take if it isn't known and the file gives none that can be right.</param>
	/// <returns>The resolution as stored, across and down.</returns>
	public (double DpiX, double DpiY) GetResolution(int? known, double usual)
	{
		return (known ?? orUsual(this.DpiX), known ?? orUsual(this.DpiY));

		double orUsual(double? dpi)
		{
			return dpi is >= 1 and <= 100_000 ? dpi.Value : usual;
		}
	}
}
