using Latiprimere.Ipp;
using Latiprimere.Windows;

namespace Latiprimere.Demo.Settings;

/// <summary>
/// The demo's settings for the Windows spooler: every property of <see cref="WindowsOptions"/> but the passwords,
/// held for the session only, and the certificate check, which is code.
/// </summary>
/// <remarks>
/// The properties have setters for the JSON reader, as <see cref="PrintSystemSettings"/> explains.
/// </remarks>
internal sealed record WindowsSettings
{
	/// <summary>Gets or sets a value indicating whether a printer ID may name any printer, on any print server.</summary>
	public bool AllowAnyPrinterName { get; set; }

	/// <summary>Gets or sets a value indicating whether PDFs go straight to the printer over IPP where they can.</summary>
	public bool PrintPdfOverIpp { get; set; }

	/// <summary>Gets or sets the IPP URIs of queues whose port doesn't give the printer's address.</summary>
	public IReadOnlyList<QueueUri> IppPrinterUris { get; set; } = [];

	/// <summary>Gets or sets a value indicating whether a WSD queue's printer is searched for by its UUID.</summary>
	public bool FindWsdPrintersByUuid { get; set; }

	/// <summary>Gets or sets a value indicating whether a WSD queue's printer found by UUID is sent PDFs only over IPPS.</summary>
	public bool RequireIppsForWsdPrinters { get; set; }

	/// <summary>Gets or sets the fingerprints of certificates trusted at any address, for PDFs over IPP.</summary>
	public IReadOnlyList<string> IppTrustedCertificateFingerprints { get; set; } = [];

	/// <summary>Gets or sets the fingerprints of certificates trusted at one printer's address, for PDFs over IPP.</summary>
	public IReadOnlyList<PrinterFingerprint> IppPrinterCertificateFingerprints { get; set; } = [];

	/// <summary>Gets or sets the user name sent to every printer over IPPS, for PDFs over IPP, or null for none.</summary>
	public string? IppSignInUserName { get; set; }

	/// <summary>Gets or sets the user names of particular printers, for PDFs over IPP.</summary>
	public IReadOnlyList<PrinterSignIn> IppPrinterSignIns { get; set; } = [];

	/// <summary>Gets or sets a value indicating whether a PDF's password may be sent over plain IPP.</summary>
	public bool IppAllowDocumentPasswordOverPlainIpp { get; set; }

	/// <summary>Gets or sets the raster formats a PDF may be rendered into for IPP, in the order they are tried.</summary>
	public IReadOnlyList<IppRasterFormat> IppRasterFormats { get; set; } = [.. new WindowsOptions().IppRasterFormats];

	/// <summary>Gets or sets the highest resolution PDF pages are rendered at for the driver, or null for no limit.</summary>
	public int? MaxRenderDpi { get; set; }

	/// <summary>Gets or sets how PDFs, images and text are drawn through the driver: as pictures or as vectors.</summary>
	public WindowsPdfRendering PdfRendering { get; set; }
}
