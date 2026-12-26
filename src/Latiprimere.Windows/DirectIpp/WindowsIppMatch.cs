using Latiprimere.Ipp;
using Latiprimere.Ipp.Documents;

namespace Latiprimere.Windows.DirectIpp;

/// <summary>
/// A queue's IPP printer, once known to take its PDF jobs, with the UUID it was found by. Kept as one object, so a
/// printer and its UUID are always replaced or forgotten together, even with several jobs at once.
/// </summary>
internal sealed record WindowsIppMatch
{
	/// <summary>Gets the printer, reached over IPP, whose job IDs start <c>ipp:</c>.</summary>
	public required IppPrinter Printer { get; init; }

	/// <summary>Gets the UUID a WSD queue's printer was found by, or <see langword="null"/> for a known URI.</summary>
	public string? Uuid { get; init; }

	/// <summary>Gets a value indicating whether the printer takes PDF as it is, rather than as raster Latiprimere
	/// renders.</summary>
	public bool TakesPdf { get; init; }

	/// <summary>Gets whether it takes a raster format Latiprimere can render PDFs to, with the route's rasteriser.
	/// </summary>
	public bool TakesRaster { get; init; }

	/// <summary>Gets the resolutions it lists (ADR 0083).</summary>
	public IReadOnlyCollection<PrintResolution> Resolutions { get; init; } = Array.Empty<PrintResolution>();

	/// <summary>Gets the pages per sheet it places itself (ADR 0083).</summary>
	public IReadOnlyCollection<int> PagesPerSheet { get; init; } = Array.Empty<int>();

	/// <summary>Gets the orientations the printer lists.</summary>
	public IReadOnlyCollection<PageOrientation> Orientations { get; init; } = Array.Empty<PageOrientation>();

	/// <summary>Gets the <c>print-color-mode</c> keywords the printer lists.</summary>
	public IReadOnlyCollection<string> ColorModes { get; init; } = Array.Empty<string>();

	/// <summary>Gets a value indicating whether the printer holds a job until Release-Job (ADR 0077).</summary>
	public bool CanHoldJobs { get; init; }

	/// <summary>Gets a value indicating whether the printer orders jobs by priority (ADR 0077).</summary>
	public bool HasPriorities { get; init; }

	/// <summary>Gets what it lists for a PIN, accounts, banner pages and what the pages hold, for the queue's
	/// capabilities (ADR 0084); <see langword="null"/> if it gave no attributes.</summary>
	public Latiprimere.Ipp.Mapping.IppOfficeSettings? Office { get; init; }

	/// <summary>Gets a value indicating whether it makes booklets itself, listing <c>booklet</c> or <c>signature</c> in
	/// <c>imposition-template-supported</c> (ADR 0084).</summary>
	public bool MakesBooklets { get; init; }

	/// <summary>
	/// Finds what of a job the printer can't carry out as the queue says it can (ADR 0067). The queue turns pages,
	/// makes them black and white and checks each page's colour itself, whatever its driver does; over IPP, a PDF the
	/// printer takes as it is is turned and made black and white only if the printer lists those, and auto is the
	/// printer's to do whether Latiprimere renders the pages or not.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <returns>The option it can't carry out, as its value's name, or <see langword="null"/> when it can carry out
	/// all of them.</returns>
	public string? FindUnsupported(PrintOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		// The spooler holds and orders jobs, so a printer that can't leaves them to the queue (ADR 0077)
		if (options.Hold && !this.CanHoldJobs)
		{
			return nameof(PrintOptions.Hold);
		}

		if (options.Priority is not null && !this.HasPriorities)
		{
			return nameof(PrintOptions.Priority);
		}

		// A booklet it doesn't make itself is laid out by the queue's GDI path, on every queue (D1 of ADR 0084)
		if (options.Booklet && !(this.TakesPdf && this.MakesBooklets))
		{
			return nameof(PrintOptions.Booklet);
		}

		// Pages it doesn't place are placed by IppPrinter only when it renders the PDF; the queue places them otherwise
		// (ADR 0083)
		bool placesPages = options.PagesPerSheet == 1 || (this.TakesPdf && this.PagesPerSheet.Contains(options.PagesPerSheet));

		if (!placesPages && !this.TakesRaster)
		{
			return nameof(PrintOptions.PagesPerSheet);
		}

		// A resolution goes only with a PDF sent as it is, and one it lists, or the queue's driver applies it; a raster
		// format's resolutions aren't known here
		if (options.Resolution is PrintResolution resolution
			&& (!this.TakesPdf || !placesPages || (this.Resolutions.Count > 0 && !this.Resolutions.Contains(resolution))))
		{
			return nameof(PrintOptions.Resolution);
		}

		if (PageTurns.IsReverse(options.Orientation) && this.TakesPdf && !this.Orientations.Contains(options.Orientation))
		{
			return options.Orientation.ToString();
		}

		bool listsBiLevel = this.ColorModes.Contains("bi-level", StringComparer.Ordinal)
							|| this.ColorModes.Contains("process-bi-level", StringComparer.Ordinal);

		return options.ColorMode switch
		{
			ColorMode.BiLevel when this.TakesPdf && !listsBiLevel                          => options.ColorMode.ToString(),
			ColorMode.Auto when !this.ColorModes.Contains("auto", StringComparer.Ordinal) => options.ColorMode.ToString(),
			_                                                                               => null,
		};
	}
}
