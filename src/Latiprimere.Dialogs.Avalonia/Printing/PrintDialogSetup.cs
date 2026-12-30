using Latiprimere.Preview;

namespace Latiprimere.Dialogs.Avalonia.Printing;

/// <summary>
/// What a <see cref="PrintDialogModel"/> is made from.
/// </summary>
internal sealed record PrintDialogSetup
{
	/// <summary>Gets where the printers are found.</summary>
	public required IPrinterCatalog Catalog { get; init; }

	/// <summary>Gets the document, or <see langword="null"/> for a dialog without one, which only chooses.</summary>
	public PrintSource? Source { get; init; }

	/// <summary>Gets a value indicating whether the dialog prints, rather than only asks what to print with.</summary>
	public bool IsPrinting { get; init; }

	/// <summary>Gets the app's options, with the job's name.</summary>
	public PrintOptions Options { get; init; } = PrintOptions.Default;

	/// <summary>Gets the settings the app wants offered.</summary>
	public required PrintOptionKinds Offered { get; init; }

	/// <summary>Gets a value indicating whether the user can open the settings window of the printer's driver.</summary>
	public bool OffersPrinterSettings { get; init; } = true;

	/// <summary>Gets a value indicating whether the user can save the document as a PDF instead of printing it.</summary>
	public bool OffersSaveAsPdf { get; init; } = true;

	/// <summary>Gets what lays the document out as it prints, or <see langword="null"/> without a PDF rasteriser.</summary>
	public PrintPreview? Preview { get; init; }

	/// <summary>Gets what is kept from one time to the next.</summary>
	public required DialogMemory Memory { get; init; }
}
