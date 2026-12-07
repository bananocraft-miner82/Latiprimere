namespace Latiprimere.Demo.Printing;

/// <summary>
/// The names of the settings' fields, for an <see cref="OptionsCheck"/> to say which it refused, and the Settings
/// page to show it beside.
/// </summary>
internal static class SettingsField
{
	/// <summary>CUPS as a whole: what its registration refused.</summary>
	public const string Cups = "Cups";

	/// <summary>The CUPS server.</summary>
	public const string CupsServer = "Cups.Server";

	/// <summary>The user name CUPS jobs are sent as.</summary>
	public const string CupsUserName = "Cups.UserName";

	/// <summary>The CUPS user name to sign in with.</summary>
	public const string CupsSignInUserName = "Cups.SignInUserName";

	/// <summary>When connections to CUPS are encrypted.</summary>
	public const string CupsEncryption = "Cups.Encryption";

	/// <summary>The CUPS connection timeout.</summary>
	public const string CupsConnectTimeout = "Cups.ConnectTimeout";

	/// <summary>The CUPS certificates trusted.</summary>
	public const string CupsFingerprints = "Cups.TrustedCertificateFingerprints";

	/// <summary>The Windows spooler as a whole: what its registration refused.</summary>
	public const string Windows = "Windows";

	/// <summary>The Windows queues' IPP URIs.</summary>
	public const string WindowsQueueUris = "Windows.IppPrinterUris";

	/// <summary>The certificates trusted at any address for Windows' PDFs over IPP.</summary>
	public const string WindowsFingerprints = "Windows.IppTrustedCertificateFingerprints";

	/// <summary>The certificates trusted by address for Windows' PDFs over IPP.</summary>
	public const string WindowsPrinterFingerprints = "Windows.IppPrinterCertificateFingerprints";

	/// <summary>The user name for every printer for Windows' PDFs over IPP.</summary>
	public const string WindowsSignInUserName = "Windows.IppSignInUserName";

	/// <summary>The user names by printer for Windows' PDFs over IPP.</summary>
	public const string WindowsPrinterSignIns = "Windows.IppPrinterSignIns";

	/// <summary>The Windows render resolution.</summary>
	public const string WindowsMaxRenderDpi = "Windows.MaxRenderDpi";

	/// <summary>How Windows draws PDFs through the driver.</summary>
	public const string WindowsPdfRendering = "Windows.PdfRendering";

	/// <summary>Network printers as a whole: what their registration refused.</summary>
	public const string Ipp = "Ipp";

	/// <summary>How long to listen for printers.</summary>
	public const string IppDiscoveryDuration = "Ipp.DiscoveryDuration";

	/// <summary>The printers added by URI.</summary>
	public const string IppPrinterUris = "Ipp.PrinterUris";

	/// <summary>The user name network printers' jobs are sent as.</summary>
	public const string IppUserName = "Ipp.UserName";

	/// <summary>The IPP connection timeout.</summary>
	public const string IppConnectTimeout = "Ipp.ConnectTimeout";

	/// <summary>The IPP upload stall timeout.</summary>
	public const string IppUploadStallTimeout = "Ipp.UploadStallTimeout";

	/// <summary>How long to retry a busy printer.</summary>
	public const string IppBusyRetryDuration = "Ipp.BusyRetryDuration";

	/// <summary>The IPP render resolution.</summary>
	public const string IppMaxRenderDpi = "Ipp.MaxRenderDpi";

	/// <summary>The certificates trusted at any address.</summary>
	public const string IppFingerprints = "Ipp.TrustedCertificateFingerprints";

	/// <summary>The certificates trusted by address.</summary>
	public const string IppPrinterFingerprints = "Ipp.PrinterCertificateFingerprints";

	/// <summary>The user name for every printer.</summary>
	public const string IppSignInUserName = "Ipp.SignInUserName";

	/// <summary>The user names by printer.</summary>
	public const string IppPrinterSignIns = "Ipp.PrinterSignIns";

	/// <summary>The largest PDF opened.</summary>
	public const string PdfiumMaxDocumentBytes = "Pdfium.MaxDocumentBytes";

	/// <summary>The memory the open PDFs may hold.</summary>
	public const string PdfiumMaxOpenDocumentBytes = "Pdfium.MaxOpenDocumentBytes";

	/// <summary>The longest a band may take to render.</summary>
	public const string PdfiumRenderTimeout = "Pdfium.RenderTimeout";

	/// <summary>PDFium as a whole: what its registration refused.</summary>
	public const string Pdfium = "Pdfium";

	/// <summary>The Status tab's poll interval.</summary>
	public const string StatusPollInterval = "Demo.StatusPollInterval";
}
