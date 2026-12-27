using Microsoft.Extensions.Logging;

namespace Latiprimere.Windows;

/// <summary>
/// What the Windows print system logs: what it carries on without, which callers aren't told.
/// </summary>
internal static partial class WindowsLog
{
	/// <summary>
	/// Logs that a driver's Print Capabilities couldn't be read, as for a driver without Print Ticket support, so its
	/// capabilities list no vendor options (ADR 0032).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The printer.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "The Print Capabilities of '{PrinterName}' couldn't be read, so its capabilities list no vendor options.")]
	internal static partial void PrintCapabilitiesUnavailable(ILogger logger, string printerName, Exception exception);

	/// <summary>
	/// Logs that a driver's Print Capabilities or default Print Ticket weren't XML (ADR 0032).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The printer.</param>
	/// <param name="exception">What the XML parser said.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "The driver of '{PrinterName}' gave Print Capabilities or a default Print Ticket that can't be read, so its vendor options may be missing or have no defaults.")]
	internal static partial void PrintCapabilitiesUnreadable(ILogger logger, string printerName, Exception exception);

	/// <summary>
	/// Logs that a driver gave no information context for a paper, so its printable area isn't known (ADR 0061).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The printer.</param>
	/// <param name="mediaSizeName">The paper's PWG name.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "The driver of '{PrinterName}' couldn't be asked for the margins of {MediaSizeName}, so its printable area isn't known.")]
	internal static partial void PrintableAreaUnreadable(ILogger logger, string printerName, string mediaSizeName);

	/// <summary>
	/// Logs that a driver gave margins for a paper that leave no room on it, which are ignored, so its printable
	/// area isn't known (ADR 0061).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The printer.</param>
	/// <param name="mediaSizeName">The paper's PWG name.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "The driver of '{PrinterName}' gave margins for {MediaSizeName} that leave no room on the paper, so they are ignored.")]
	internal static partial void ImplausibleMargins(ILogger logger, string printerName, string mediaSizeName);

	/// <summary>
	/// Logs that a driver's Print Capabilities couldn't be read, so it is taken not to offer borderless printing
	/// (ADR 0061).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The printer.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "The Print Capabilities of '{PrinterName}' couldn't be read, so it is taken not to offer borderless printing.")]
	internal static partial void BorderlessCapabilitiesUnavailable(ILogger logger, string printerName, Exception exception);

	/// <summary>
	/// Logs that a driver couldn't be asked for a paper's margins for an image or text laid out here, so the layout
	/// keeps its own (ADR 0061).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The printer.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "The driver of '{PrinterName}' couldn't be asked for the paper's margins, so an image or text laid out here keeps its own.")]
	internal static partial void LayoutMarginsUnavailable(ILogger logger, string printerName, Exception exception);

	/// <summary>
	/// Logs that a WSD queue's printer was found over mDNS by the UUID its port records, and its PDF jobs go to it
	/// over IPP (ADR 0036).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The queue.</param>
	/// <param name="printerUri">The printer's IPP URI.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "The WSD queue '{PrinterName}' is the printer at {PrinterUri}, by its UUID, so its PDF jobs go there over IPP.")]
	internal static partial void IppPrinterMatched(ILogger logger, string printerName, Uri printerUri);

	/// <summary>
	/// Logs that the printer where a WSD queue's UUID was found reports another UUID, or none (ADR 0036).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The queue.</param>
	/// <param name="printerUri">Where it was found.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "The printer at {PrinterUri} doesn't report the UUID the WSD queue '{PrinterName}' records, so the job goes through the queue.")]
	internal static partial void IppPrinterNotMatched(ILogger logger, string printerName, Uri printerUri);

	/// <summary>
	/// Logs that more than one host announced a WSD queue's printer UUID, so none is trusted with its jobs.
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="uuid">The UUID.</param>
	/// <param name="hosts">The hosts that announced it.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "More than one host on the network announces the printer UUID {Uuid}: {Hosts}. Another device may be claiming to be the printer, so the WSD queue's jobs go through the queue. Give the queue's IPP URI in WindowsOptions.IppPrinterUris to send them to the printer.")]
	internal static partial void IppPrinterUuidDisputed(ILogger logger, string uuid, string hosts);

	/// <summary>
	/// Logs that a WSD queue's printer found by UUID has no IPPS address, which
	/// <see cref="WindowsOptions.RequireIppsForWsdPrinters"/> needs.
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The queue.</param>
	/// <param name="printerUri">Its plain IPP address.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "The printer of the WSD queue '{PrinterName}', at {PrinterUri}, announces no IPPS address, which WindowsOptions.RequireIppsForWsdPrinters needs, so the job goes through the queue.")]
	internal static partial void IppPrinterHasNoSecureAddress(ILogger logger, string printerName, Uri printerUri);

	/// <summary>
	/// Logs that a WSD queue's printer, reached over IPPS before, now announces no IPPS address, so its jobs go through
	/// the queue rather than over plain IPP (<see cref="WindowsOptions.IppAllowPlainIppAfterIpps"/>).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The queue.</param>
	/// <param name="printerUri">The plain IPP address it announces.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "The printer of the WSD queue '{PrinterName}' was reached over IPPS before, but is now announced at {PrinterUri} only, over plain IPP. Another device may be forcing its jobs onto plain IPP, so they go through the queue. Set WindowsOptions.IppAllowPlainIppAfterIpps to allow plain IPP.")]
	internal static partial void IppPrinterLostSecureAddress(ILogger logger, string printerName, Uri printerUri);

	/// <summary>
	/// Logs that searching the network for a WSD queue's printer failed (ADR 0036).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "Searching the network for a WSD queue's IPP printer failed, so its jobs go through the queue.")]
	internal static partial void IppPrinterSearchFailed(ILogger logger, Exception exception);

	/// <summary>
	/// Logs that a PDF couldn't be planned as raster for a queue's IPP printer, so the driver prints it (ADR 0036).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The queue.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "The PDF can't be sent as raster to the IPP printer of '{PrinterName}', so the job goes through the queue.")]
	internal static partial void RasterNotPossible(ILogger logger, string printerName, Exception exception);

	/// <summary>
	/// Logs that a queue's IPP printer presented a certificate that isn't trusted, so its jobs go through the queue.
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The queue's name.</param>
	/// <param name="printerUri">The printer's IPPS address.</param>
	/// <param name="fingerprint">The certificate's SHA-256 fingerprint, to pin.</param>
	/// <param name="exception">The refusal.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "The IPP printer of '{PrinterName}' at {PrinterUri} presented a certificate that isn't trusted, with SHA-256 fingerprint {Fingerprint}, so the job goes through the queue. If that is the fingerprint the printer's own web page shows, add it to WindowsOptions.IppTrustedCertificateFingerprints to send its PDF jobs over IPPS.")]
	internal static partial void IppCertificateNotTrusted(ILogger logger, string printerName, Uri printerUri, string fingerprint, Exception exception);

	/// <summary>
	/// Logs that a queue's IPP printer couldn't be asked about a job, so it goes through the queue.
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The queue's name.</param>
	/// <param name="printerUri">The printer's address.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "The IPP printer of '{PrinterName}' at {PrinterUri} couldn't be reached or refused to say what it takes, so the job goes through the queue.")]
	internal static partial void IppPrinterUnavailable(ILogger logger, string printerName, Uri printerUri, Exception exception);

	/// <summary>
	/// Logs that a queue's IPP printer asks for authentication it won't be given, so its jobs go through the queue.
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The queue's name.</param>
	/// <param name="printerUri">The printer's address.</param>
	/// <param name="authentication">Its <c>uri-authentication-supported</c> keyword for that address.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "The IPP printer of '{PrinterName}' at {PrinterUri} asks for '{Authentication}' authentication, and is sent no password there: WindowsOptions.IppCredentials and IppPrinterCredentials are sent only over IPPS, with HTTP Basic. Its jobs go through the queue.")]
	internal static partial void IppPrinterNeedsAuthentication(ILogger logger, string printerName, Uri printerUri, string authentication);

	/// <summary>
	/// Logs that a queue's IPP printer couldn't be reached at its IPPS address, so its plain IPP address is used.
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The queue's name.</param>
	/// <param name="secureUri">The IPPS address tried first.</param>
	/// <param name="printerUri">The plain IPP address used instead.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "The encrypted connection to the IPP printer of '{PrinterName}' at {SecureUri} couldn't be opened, because its certificate isn't trusted or nothing answered there, so {PrinterUri} is used instead.")]
	internal static partial void IppSecureAddressUnusable(ILogger logger, string printerName, Uri secureUri, Uri printerUri, Exception exception);

	/// <summary>
	/// Logs that a queue's IPP printer couldn't be asked for its details, so they are left empty (ADR 0059).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The queue's name.</param>
	/// <param name="printerUri">The printer's address.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "The IPP printer of '{PrinterName}' at {PrinterUri} couldn't be asked for its details, so they are left empty.")]
	internal static partial void IppPrinterDetailsUnavailable(ILogger logger, string printerName, Uri printerUri, Exception exception);

	/// <summary>
	/// Logs that a queue's IPP printer couldn't be asked for its jobs, so only the spooler's are listed (ADR 0070).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The queue's name.</param>
	/// <param name="printerUri">The printer's address.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "The IPP printer of '{PrinterName}' at {PrinterUri} couldn't be asked for its jobs, so only the spooler's are listed.")]
	internal static partial void IppPrinterJobsUnavailable(ILogger logger, string printerName, Uri printerUri, Exception exception);

	/// <summary>
	/// Logs that a queue's IPP printer couldn't be asked for its supplies, so its driver is asked (ADR 0066).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The queue's name.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "The IPP printer of '{PrinterName}' couldn't be asked for its supplies, so its driver is asked.")]
	internal static partial void IppSuppliesUnavailable(ILogger logger, string printerName, Exception exception);

	/// <summary>
	/// Logs that a queue's driver couldn't be asked for its consumables, so its status gives no supplies for a minute
	/// (ADR 0066).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The queue's name.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "The driver of '{PrinterName}' couldn't be asked for its consumables, so its status gives no supplies for a minute.")]
	internal static partial void DriverSuppliesUnavailable(ILogger logger, string printerName, Exception exception);

	/// <summary>
	/// Logs that a queue's IPP printer can't carry out an orientation or colour mode the queue offers, so the job goes
	/// through the queue (ADR 0067).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The queue's name.</param>
	/// <param name="printerUri">The IPP printer.</param>
	/// <param name="option">The option, such as <c>ReversePortrait</c>.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "The IPP printer of '{PrinterName}' at {PrinterUri} doesn't list {Option}, which the queue prints itself, so the job goes through the queue.")]
	internal static partial void IppPrinterLacksOption(ILogger logger, string printerName, Uri printerUri, string option);

	/// <summary>
	/// Logs that a queue's driver couldn't be switched between colour and monochrome for a page of an auto job, so the
	/// rest of the job keeps the setting it has (ADR 0067).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The queue's name.</param>
	/// <param name="error">The Windows error code.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "The driver of '{PrinterName}' couldn't be switched between colour and monochrome for a page (error {Error}), so the rest of the job keeps the setting it has.")]
	internal static partial void PageColorNotSet(ILogger logger, string printerName, int error);

	/// <summary>
	/// Logs that <see cref="WindowsPdfRendering.Vector"/> is set but the PDF rasteriser can't draw onto a device
	/// context, so pages are drawn as pictures. Logged once per print system (ADR 0071).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="rasterizerType">The rasteriser's document type.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "Vector PDF rendering is set, but the PDF rasteriser's documents ({RasterizerType}) can't draw onto a device context, so pages are drawn as pictures.")]
	internal static partial void VectorRenderingUnavailable(ILogger logger, string rasterizerType);

	/// <summary>
	/// Logs that a job set quality and resolution, and the driver, which keeps them in one setting, was sent the
	/// resolution (ADR 0083).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The printer.</param>
	/// <param name="quality">The quality left out.</param>
	/// <param name="resolution">The resolution sent.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "The job for '{PrinterName}' set quality {Quality} and resolution {Resolution}; the driver keeps them in one setting, so only the resolution is sent. WindowsOptions.QualityWithResolution chooses which.")]
	internal static partial void QualityNotSent(ILogger logger, string printerName, PrintQuality quality, PrintResolution resolution);

	/// <summary>
	/// Logs that a job set quality and resolution, and the driver, which keeps them in one setting, was sent the
	/// quality, as <see cref="WindowsOptions.QualityWithResolution"/> says (ADR 0083).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The printer.</param>
	/// <param name="resolution">The resolution left out.</param>
	/// <param name="quality">The quality sent.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "The job for '{PrinterName}' set resolution {Resolution} and quality {Quality}; the driver keeps them in one setting, so only the quality is sent, as WindowsOptions.QualityWithResolution says.")]
	internal static partial void ResolutionNotSent(ILogger logger, string printerName, PrintResolution resolution, PrintQuality quality);
}
