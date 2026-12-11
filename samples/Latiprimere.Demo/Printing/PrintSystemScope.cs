namespace Latiprimere.Demo.Printing;

/// <summary>
/// Which settings a password or a trusted certificate goes in: a print system's, or Windows' PDFs over IPP.
/// </summary>
internal enum PrintSystemScope
{
	/// <summary>The CUPS server (<c>CupsOptions.Credentials</c>).</summary>
	CupsServer,

	/// <summary>Network printers over IPPS: every one, or one by URI (<c>IppNetworkOptions.Credentials</c>, <c>PrinterCredentials</c>).</summary>
	IppPrinters,

	/// <summary>Windows' PDFs over IPP: every printer, or one by URI (<c>WindowsOptions.IppCredentials</c>, <c>IppPrinterCredentials</c>).</summary>
	WindowsIpp,
}
