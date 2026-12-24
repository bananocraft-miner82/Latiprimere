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

	/// <summary>The CUPS server's Kerberos principal.</summary>
	public const string CupsKerberosPrincipal = "Cups.KerberosPrincipal";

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

	/// <summary>The Kerberos principal of every printer.</summary>
	public const string IppKerberosPrincipal = "Ipp.KerberosPrincipal";

	/// <summary>The user name for every printer.</summary>
	public const string IppSignInUserName = "Ipp.SignInUserName";

	/// <summary>The user names by printer.</summary>
	public const string IppPrinterSignIns = "Ipp.PrinterSignIns";

	/// <summary>Printers on port 9100 as a whole: what their registration refused.</summary>
	public const string AppSocket = "AppSocket";

	/// <summary>The printers on port 9100, by address.</summary>
	public const string AppSocketPrinters = "AppSocket.Printers";

	/// <summary>The default printer on port 9100.</summary>
	public const string AppSocketDefaultPrinter = "AppSocket.DefaultPrinterAddress";

	/// <summary>The AppSocket connection timeout.</summary>
	public const string AppSocketConnectTimeout = "AppSocket.ConnectTimeout";

	/// <summary>How long to keep trying a printer that refuses the connection.</summary>
	public const string AppSocketBusyRetryDuration = "AppSocket.BusyRetryDuration";

	/// <summary>The AppSocket upload stall timeout.</summary>
	public const string AppSocketUploadStallTimeout = "AppSocket.UploadStallTimeout";

	/// <summary>The longest wait for the printer to close the connection.</summary>
	public const string AppSocketCloseTimeout = "AppSocket.CloseTimeout";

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
