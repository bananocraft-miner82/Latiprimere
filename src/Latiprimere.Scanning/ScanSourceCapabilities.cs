namespace Latiprimere.Scanning;

/// <summary>
/// What a scanner can do from one place: the glass, or the feeder with one side or both.
/// </summary>
public sealed record ScanSourceCapabilities
{
	/// <summary>
	/// How much larger than the area scanned a sheet may be, in millimetres, and still count as fitting: scanners round
	/// their areas, some to just under the paper's own size.
	/// </summary>
	private const double ToleranceMillimeters = 1;

	/// <summary>
	/// Gets the widest area it scans, in millimetres.
	/// </summary>
	public required double MaximumWidthMillimeters { get; init; }

	/// <summary>
	/// Gets the longest area it scans, in millimetres.
	/// </summary>
	public required double MaximumHeightMillimeters { get; init; }

	/// <summary>
	/// Gets the narrowest area it scans, in millimetres, or 0 if the scanner doesn't say.
	/// </summary>
	public double MinimumWidthMillimeters { get; init; }

	/// <summary>
	/// Gets the shortest area it scans, in millimetres, or 0 if the scanner doesn't say.
	/// </summary>
	public double MinimumHeightMillimeters { get; init; }

	/// <summary>
	/// Gets the colours it scans in, never <see cref="ScanColorMode.Automatic"/>. Empty if the scanner doesn't say;
	/// any is then tried.
	/// </summary>
	public IReadOnlyList<ScanColorMode> ColorModes { get; init; } = [];

	/// <summary>
	/// Gets the resolutions it scans at, in dots per inch, lowest first. Empty if the scanner doesn't say; any is then
	/// tried. Those that differ across and down the page, as a fax's do, are left out.
	/// </summary>
	public IReadOnlyList<int> Resolutions { get; init; } = [];

	/// <summary>
	/// Gets the formats it gives scans in. Empty if the scanner doesn't say; any is then tried.
	/// </summary>
	public IReadOnlyList<ScanFormat> Formats { get; init; } = [];

	/// <summary>
	/// Tells whether it scans the whole of a size of paper, as <see cref="ScanOptions.MediaSize"/> asks.
	/// </summary>
	/// <param name="size">The size, its width across the scanner.</param>
	/// <returns><see langword="true"/> if the size is neither too large nor too small, give or take a
	/// millimetre.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="size"/> is <see langword="null"/>.</exception>
	public bool Fits(MediaSize size)
	{
		ArgumentNullException.ThrowIfNull(size);

		return size.WidthMillimeters <= this.MaximumWidthMillimeters + ScanSourceCapabilities.ToleranceMillimeters
			   && size.HeightMillimeters <= this.MaximumHeightMillimeters + ScanSourceCapabilities.ToleranceMillimeters
			   && size.WidthMillimeters >= this.MinimumWidthMillimeters - ScanSourceCapabilities.ToleranceMillimeters
			   && size.HeightMillimeters >= this.MinimumHeightMillimeters - ScanSourceCapabilities.ToleranceMillimeters;
	}
}
