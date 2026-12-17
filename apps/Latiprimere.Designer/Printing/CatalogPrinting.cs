namespace Latiprimere.Designer.Printing;

/// <summary>
/// Printing through Latiprimere's catalog of every print system on this machine and network.
/// </summary>
/// <param name="catalog">The catalog.</param>
internal sealed class CatalogPrinting(IPrinterCatalog catalog) : IPrinting
{
	/// <summary>The sizes offered for a printer that lists none: Latiprimere's built-in sizes.</summary>
	public static IReadOnlyList<MediaSize> CommonSizes { get; } =
	[
		MediaSize.A4, MediaSize.Letter, MediaSize.A3, MediaSize.A5, MediaSize.A6, MediaSize.Legal, MediaSize.Tabloid,
		MediaSize.Executive, MediaSize.EnvelopeDL, MediaSize.EnvelopeC5, MediaSize.Envelope10, MediaSize.Photo4x6,
		MediaSize.Photo5x7,
	];

	/// <inheritdoc/>
	public async Task<IReadOnlyList<PrinterInfo>> GetPrintersAsync(CancellationToken cancellationToken)
	{
		PrinterListing listing = await catalog.GetPrinterListingAsync(cancellationToken);

		return [.. listing.Printers.OrderByDescending(printer => printer.IsDefault).ThenBy(printer => printer.Name, StringComparer.CurrentCultureIgnoreCase)];
	}

	/// <inheritdoc/>
	public async Task<IReadOnlyList<MediaSize>> GetPaperAsync(string printerId, CancellationToken cancellationToken)
	{
		try
		{
			IPrinter printer = await catalog.GetPrinterAsync(printerId, cancellationToken);
			PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(cancellationToken);

			return capabilities.MediaSizes.Count > 0 ? capabilities.MediaSizes : CatalogPrinting.CommonSizes;
		}
		catch (PrintException)
		{
			// The paper isn't needed to print: the printer's own default is used if none is chosen
			return CatalogPrinting.CommonSizes;
		}
	}

	/// <inheritdoc/>
	public async Task PrintAsync(string printerId, byte[] pdf, PrintOptions options, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(pdf);
		ArgumentNullException.ThrowIfNull(options);

		IPrinter printer = await catalog.GetPrinterAsync(printerId, cancellationToken);
		using MemoryStream stream = new MemoryStream(pdf, writable: false);
		await printer.SubmitAsync(PrintContent.FromPdf(stream), options, cancellationToken);
	}
}
