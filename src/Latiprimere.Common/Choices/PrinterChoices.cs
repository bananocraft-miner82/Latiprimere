namespace Latiprimere;

/// <summary>
/// What a print screen offers for a printer, where that takes more than the list in its capabilities.
/// </summary>
internal static class PrinterChoices
{
	/// <summary>The paper sizes people use, for a printer that lists none.</summary>
	private static readonly MediaSize[] CommonPaper =
	[
		MediaSize.A4, MediaSize.Letter, MediaSize.A3, MediaSize.A5, MediaSize.A6, MediaSize.Legal, MediaSize.Tabloid,
		MediaSize.Executive, MediaSize.EnvelopeDL, MediaSize.EnvelopeC5, MediaSize.Envelope10, MediaSize.Photo4x6,
		MediaSize.Photo5x7
	];

	/// <summary>The counts of pages on each sheet that people use.</summary>
	private static readonly int[] CommonPagesPerSheet = [2, 4, 6, 9, 16];

	/// <summary>
	/// Lists the paper sizes to offer: the printer's; the common ones that fit, where it gives only ranges for custom
	/// sizes; or the common ones, where it says nothing.
	/// </summary>
	/// <param name="capabilities">What the printer can do.</param>
	/// <returns>The sizes, each name once.</returns>
	internal static IEnumerable<MediaSize> ListPaper(PrinterCapabilities capabilities)
	{
		ArgumentNullException.ThrowIfNull(capabilities);

		if (capabilities.MediaSizes.Count > 0)
		{
			return capabilities.MediaSizes.DistinctBy(size => size.Name, StringComparer.Ordinal);
		}

		return capabilities.CustomMediaSizes.Count == 0
			? PrinterChoices.CommonPaper
			: PrinterChoices.CommonPaper.Where(size => capabilities.CustomMediaSizes.Any(range => range.Contains(size)));
	}

	/// <summary>
	/// Lists the counts of pages on each sheet to offer: those the printer places, and, where Latiprimere places them, the
	/// common ones and the one already asked for (ADR 0083).
	/// </summary>
	/// <param name="capabilities">What the printer can do.</param>
	/// <param name="asked">The count already asked for; 1 for none.</param>
	/// <returns>The counts above one, smallest first.</returns>
	internal static IEnumerable<int> ListPagesPerSheet(PrinterCapabilities capabilities, int asked)
	{
		ArgumentNullException.ThrowIfNull(capabilities);

		int most = capabilities.MaxPagesPerSheet ?? 0;
		IEnumerable<int> placed = PrinterChoices.CommonPagesPerSheet.Append(asked).Where(count => count <= most);

		return capabilities.PagesPerSheet.Concat(placed).Where(count => count > 1).Distinct().Order();
	}
}
