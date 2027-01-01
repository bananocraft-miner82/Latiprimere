using Latiprimere.Ipp.Raster;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Latiprimere.Ipp;

/// <summary>
/// What the IPP print systems log: what they carry on without, which callers aren't told.
/// </summary>
internal static partial class IppLog
{
	/// <summary>The category the IPP and CUPS print systems log under.</summary>
	internal const string Category = "Latiprimere.Ipp";

	/// <summary>
	/// Creates the logger the print systems use.
	/// </summary>
	/// <param name="loggerFactory">The application's logger factory, or <see langword="null"/>.</param>
	/// <returns>The logger; one that logs nothing without a factory.</returns>
	internal static ILogger CreateLogger(ILoggerFactory? loggerFactory)
	{
		return loggerFactory?.CreateLogger(IppLog.Category) ?? NullLogger.Instance;
	}

	/// <summary>
	/// Logs that a printer's vendor options couldn't be read, so its capabilities list none (ADR 0032).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerUri">The printer.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "The vendor options of {PrinterUri} couldn't be read, so its capabilities list none.")]
	internal static partial void VendorOptionsUnreadable(ILogger logger, Uri printerUri, Exception exception);

	/// <summary>
	/// Logs that a printer couldn't check a job's attributes with Validate-Job, as when busy, so the job was sent
	/// without that check (ADR 0033).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerUri">The printer.</param>
	/// <param name="exception">What it answered.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "{PrinterUri} couldn't validate the job's attributes now, so the job is sent without that check.")]
	internal static partial void ValidationSkipped(ILogger logger, Uri printerUri, Exception exception);

	/// <summary>
	/// Logs that a printer takes a job but says it doesn't support some of its settings, so it may print without them
	/// (ADR 0033).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerUri">The printer.</param>
	/// <param name="attributes">The settings' IPP names.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "{PrinterUri} says it doesn't support these settings as asked, so the job may print without them: {Attributes}.")]
	internal static partial void SettingsIgnored(ILogger logger, Uri printerUri, string attributes);

	/// <summary>
	/// Logs that a printer's <c>media-col-database</c> couldn't be read, so its margins come from the four
	/// <c>media-*-margin-supported</c> attributes, one answer for every size (ADR 0061).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerUri">The printer.</param>
	/// <param name="exception">Why it couldn't be read.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "The margins for each paper size at {PrinterUri} couldn't be read, as it refused the request or its answer was too large or unreadable, so its general margins are used for every size, and may offer borderless printing on sizes that can't have it.")]
	internal static partial void PaperMarginsDatabaseUnreadable(ILogger logger, Uri printerUri, Exception exception);

	/// <summary>
	/// Logs that a printer refused even the request for its general margins, so it is taken not to say where it
	/// prints, and isn't asked again for a few minutes (ADR 0061).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerUri">The printer.</param>
	/// <param name="exception">What it answered.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "{PrinterUri} refused the request for its margins, so no printable areas are known for it.")]
	internal static partial void PaperMarginsRefused(ILogger logger, Uri printerUri, Exception exception);

	/// <summary>
	/// Logs that a printer's margins couldn't be read for its capabilities, which list no printable areas then
	/// (ADR 0061).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerUri">The printer.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "The margins of {PrinterUri} couldn't be read, so its capabilities list no printable areas.")]
	internal static partial void PaperMarginsUnavailable(ILogger logger, Uri printerUri, Exception exception);

	/// <summary>
	/// Logs that a printer gives margins for a paper size that leave no room on it, which are ignored, so the size
	/// has no printable area (ADR 0061).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerUri">The printer.</param>
	/// <param name="mediaSizeName">The size's PWG name.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "{PrinterUri} gives margins for {MediaSizeName} that leave no room on the paper, so they are ignored.")]
	internal static partial void ImplausibleMargins(ILogger logger, Uri printerUri, string mediaSizeName);

	/// <summary>
	/// Logs that a printer's margins couldn't be read for a document laid out here, so the layout keeps its own
	/// (ADR 0061).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerUri">The printer.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "The margins of {PrinterUri} couldn't be read, so a document laid out here keeps its own.")]
	internal static partial void LayoutMarginsUnavailable(ILogger logger, Uri printerUri, Exception exception);

	/// <summary>
	/// Logs that a PDF is sent as raster to a printer that can't take PDF (ADR 0035).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerUri">The printer.</param>
	/// <param name="mimeType">The raster format's MIME type.</param>
	/// <param name="colorSpace">The colour space.</param>
	/// <param name="dpi">The resolution, such as 600, or 600x1200 where it differs across and down.</param>
	/// <param name="gzip">Whether the upload is gzipped.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "{PrinterUri} doesn't take PDF, so the PDF is sent as {MimeType}, {ColorSpace} at {Dpi} dpi, gzipped: {Gzip}.")]
	internal static partial void PrintingAsRaster(ILogger logger, Uri printerUri, string mimeType, RasterColorSpace colorSpace, RasterResolution dpi, bool gzip);

	/// <summary>
	/// Logs that a password-protected PDF is sent as raster, rather than with its password, as the connection to the
	/// printer isn't protected.
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerUri">The printer.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "{PrinterUri} takes a PDF's password, but isn't reached over IPPS, so the password-protected PDF is rendered here and sent as raster instead.")]
	internal static partial void PasswordWithheldOverPlainIpp(ILogger logger, Uri printerUri);

	/// <summary>
	/// Logs that an image or text is sent as a PDF Latiprimere laid out, as the printer can't take it itself (ADR 0047,
	/// ADR 0048).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerUri">The printer.</param>
	/// <param name="format">The document's format.</param>
	/// <param name="landscape">Whether the pages are landscape.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "{PrinterUri} doesn't take {Format} documents as they are, so the document is laid out and sent as a PDF, landscape: {Landscape}.")]
	internal static partial void PrintingConvertedAsPdf(ILogger logger, Uri printerUri, DocumentFormat format, bool landscape);

	/// <summary>
	/// Logs that a job's documents were combined into one PDF, to be sent as one document (ADR 0087).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerUri">The printer.</param>
	/// <param name="count">The number of documents.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "The job's {Count} documents for {PrinterUri} were combined into one PDF, so the printer copies and finishes them as one set.")]
	internal static partial void PrintingDocumentsCombined(ILogger logger, Uri printerUri, int count);

	/// <summary>
	/// Logs that a PDF's pages were turned here, and shrunk to fit, for a print system that would cut them off
	/// (ADR 0067).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerUri">The printer.</param>
	/// <param name="orientation">How they were turned.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "The PDF's pages for {PrinterUri} were turned and shrunk to fit before they were sent, orientation: {Orientation}.")]
	internal static partial void PrintingTurnedPdf(ILogger logger, Uri printerUri, PageOrientation orientation);

	/// <summary>
	/// Logs that a PDF's pages couldn't be turned here, as when it is protected, so the print system turns them and may
	/// cut off their ends (ADR 0067).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="exception">Why.</param>
	/// <param name="printerUri">The printer.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "The PDF's pages for {PrinterUri} couldn't be turned before they were sent, so the print system turns them, and may cut off what doesn't fit the paper.")]
	internal static partial void PdfNotTurned(ILogger logger, Exception exception, Uri printerUri);

	/// <summary>
	/// Logs that a job's documents of raw data were sent one by one, by Create-Job and Send-Document (ADR 0087).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerUri">The printer.</param>
	/// <param name="count">The number of documents.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "The job's {Count} documents of raw data for {PrinterUri} were sent by Create-Job and a Send-Document for each.")]
	internal static partial void PrintingDocumentsSentSeparately(ILogger logger, Uri printerUri, int count);

	/// <summary>
	/// Logs that a job left part-sent couldn't be cancelled, so it may print what it was sent, or wait for the printer to
	/// give up on it (ADR 0087).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="exception">Why it couldn't be cancelled.</param>
	/// <param name="printerUri">The printer.</param>
	/// <param name="jobNumber">The job.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "Job {JobNumber} on {PrinterUri} was left part-sent and couldn't be cancelled.")]
	internal static partial void PartSentJobNotCancelled(ILogger logger, Exception exception, Uri printerUri, int jobNumber);

	/// <summary>
	/// Logs that a printer couldn't be asked for an attribute a job's option is sent by, so the option goes as it is
	/// and the printer decides (ADR 0067).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerUri">The printer.</param>
	/// <param name="attribute">The attribute, such as <c>print-color-mode-supported</c>.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "{PrinterUri} couldn't be asked for {Attribute}, so the job's option is sent as it is and the printer decides.")]
	internal static partial void AttributeUnavailable(ILogger logger, Uri printerUri, string attribute, Exception exception);

	/// <summary>
	/// Logs that a printer's IPPS address couldn't be used, for an untrusted certificate or because nothing answered
	/// there, so it is reached over plain IPP (ADR 0037). A warning: its documents then travel unencrypted, which a
	/// device answering in the printer's place could also cause (ADR 0058).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="secureUri">The IPPS address.</param>
	/// <param name="printerUri">The plain IPP address used instead.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "The encrypted connection to {SecureUri} couldn't be opened, because its certificate isn't trusted or nothing answered there, so {PrinterUri} is used instead, without encryption. Set IppNetworkOptions.RequireEncryption to refuse it instead.")]
	internal static partial void SecureAddressUnusable(ILogger logger, Uri secureUri, Uri printerUri, Exception exception);

	/// <summary>
	/// Logs the printers read from the address store (ADR 0038).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="path">The file.</param>
	/// <param name="count">How many printers it remembers.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "Read {Count} remembered printer addresses from {Path}.")]
	internal static partial void AddressStoreLoaded(ILogger logger, string path, int count);

	/// <summary>
	/// Logs that searching the network for printers failed, so only the configured printers are listed.
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "Searching the network for printers failed, so only the configured printers are listed.")]
	internal static partial void DiscoveryFailed(ILogger logger, Exception exception);

	/// <summary>
	/// Logs that the address store doesn't exist yet, so nothing is remembered (ADR 0038).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="path">The file.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "There is no address store at {Path} yet, so no printer addresses are remembered.")]
	internal static partial void AddressStoreMissing(ILogger logger, string path);

	/// <summary>
	/// Logs that the address store couldn't be read, so nothing is remembered (ADR 0038).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="path">The file.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "The address store at {Path} couldn't be read, so no printer addresses are remembered; it is written afresh at the next change.")]
	internal static partial void AddressStoreUnreadable(ILogger logger, string path, Exception exception);

	/// <summary>
	/// Logs that the address store is in a later format, so it is neither read nor written (ADR 0038).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="path">The file.</param>
	/// <param name="version">The file's format version.</param>
	/// <param name="supportedVersion">The latest format this version reads.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "The address store at {Path} is in format {Version}, later than the {SupportedVersion} this version of Latiprimere reads, so no printer addresses are remembered and the file is left as it is.")]
	internal static partial void AddressStoreNewerFormat(ILogger logger, string path, int version, int supportedVersion);

	/// <summary>
	/// Logs that the address store couldn't be written (ADR 0038).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="path">The file.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "The address store at {Path} couldn't be written; the next change tries again.")]
	internal static partial void AddressStoreNotSaved(ILogger logger, string path, Exception exception);

	/// <summary>
	/// Logs that requests to a server carry a Kerberos token, and for which principal (ADR 0086). The token itself is
	/// never logged.
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="serverUri">The server.</param>
	/// <param name="servicePrincipalName">The server's principal the tokens are for.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "Requests to {ServerUri} carry a Kerberos token for {ServicePrincipalName}.")]
	internal static partial void KerberosOn(ILogger logger, Uri serverUri, string servicePrincipalName);

	/// <summary>
	/// Logs that requests over IPPS to every printer shared Kerberos can name carry a token, and for which principal
	/// (ADR 0086). The token itself is never logged.
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printers">Which printers: those in <c>PrinterUris</c>, or every one with a host name.</param>
	/// <param name="servicePrincipalName">The principal the tokens are for, or how it's named.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "Requests over IPPS to {Printers} carry a Kerberos token for {ServicePrincipalName}.")]
	internal static partial void KerberosOnForPrinters(ILogger logger, string printers, string servicePrincipalName);
}
