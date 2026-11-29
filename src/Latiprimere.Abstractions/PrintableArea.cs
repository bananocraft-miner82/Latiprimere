namespace Latiprimere;

/// <summary>
/// Where on one paper size a printer can print, and whether it can print to the edge.
/// </summary>
/// <remarks>
/// Read for every size with <see cref="PrinterCapabilities.PrintableAreas"/>, or for one with
/// <see cref="IPrinter.GetPrintableAreaAsync"/>, which Windows printers answer and their capabilities don't.
/// </remarks>
public sealed record PrintableArea
{
	/// <summary>
	/// Gets the paper size, as the printer lists it, or, for a custom size the printer doesn't list, as it was asked
	/// for.
	/// </summary>
	public required MediaSize Size { get; init; }

	/// <summary>
	/// Gets what the printer keeps clear on this size when a job isn't borderless.
	/// </summary>
	/// <remarks>
	/// Where the printer gives different margins for different trays or kinds of paper, these are the largest on each
	/// side, so content inside them prints whichever is used.
	/// </remarks>
	public required PageMargins Margins { get; init; }

	/// <summary>
	/// Gets a value indicating whether the printer can print this size to the edge, with
	/// <see cref="PrintOptions.Borderless"/>.
	/// </summary>
	public bool CanPrintBorderless { get; init; }
}
