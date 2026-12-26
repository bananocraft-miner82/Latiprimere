using Latiprimere.Ipp;

namespace Latiprimere.Demo.Settings;

/// <summary>
/// The demo's settings for network printers: every property of <see cref="IppNetworkOptions"/> but the passwords,
/// held for the session only, the certificate check, which is code, and the address store, which is the demo's own
/// file.
/// </summary>
/// <remarks>
/// The properties have setters for the JSON reader, as <see cref="PrintSystemSettings"/> explains.
/// </remarks>
internal sealed record IppSettings
{
	/// <summary>Gets or sets a value indicating whether printers are found on the local network.</summary>
	public bool EnableDiscovery { get; set; } = true;

	/// <summary>Gets or sets how long to listen for printers' announcements.</summary>
	public TimeSpan DiscoveryDuration { get; set; } = IppNetworkOptions.DefaultDiscoveryDuration;

	/// <summary>Gets or sets the URIs of printers added by hand.</summary>
	public IReadOnlyList<string> PrinterUris { get; set; } = [];

	/// <summary>Gets or sets a value indicating whether a printer ID may name any IPP URI.</summary>
	public bool AllowAnyPrinterUri { get; set; }

	/// <summary>Gets or sets the longest wait for a connection to open.</summary>
	public TimeSpan ConnectTimeout { get; set; } = IppNetworkOptions.DefaultConnectTimeout;

	/// <summary>Gets or sets the longest a printer may go without taking more of a job.</summary>
	public TimeSpan UploadStallTimeout { get; set; } = IppNetworkOptions.DefaultUploadStallTimeout;

	/// <summary>Gets or sets how long to keep resending a job to a busy printer.</summary>
	public TimeSpan BusyRetryDuration { get; set; } = IppNetworkOptions.DefaultBusyRetryDuration;

	/// <summary>Gets or sets the name sent as <c>requesting-user-name</c>, or null for the operating system's.</summary>
	public string? UserName { get; set; }

	/// <summary>Gets or sets a value indicating whether a job is checked with Validate-Job first.</summary>
	public bool ValidateJobs { get; set; } = true;

	/// <summary>Gets or sets the raster formats a PDF may be rendered into, in the order they are tried.</summary>
	public IReadOnlyList<IppRasterFormat> RasterFormats { get; set; } = [.. new IppNetworkOptions().RasterFormats];

	/// <summary>Gets or sets the highest resolution a PDF is rendered at, or null for the printer's own.</summary>
	public int? MaxRenderDpi { get; set; }

	/// <summary>Gets or sets the fingerprints of certificates trusted at any address.</summary>
	public IReadOnlyList<string> TrustedCertificateFingerprints { get; set; } = [];

	/// <summary>Gets or sets the fingerprints of certificates trusted at one printer's address.</summary>
	public IReadOnlyList<PrinterFingerprint> PrinterCertificateFingerprints { get; set; } = [];

	/// <summary>Gets or sets a value indicating whether every request goes over IPPS.</summary>
	public bool RequireEncryption { get; set; }

	/// <summary>Gets or sets a value indicating whether a printer reached over IPPS may later be reached over plain IPP.</summary>
	public bool AllowPlainIppAfterIpps { get; set; }

	/// <summary>Gets or sets a value indicating whether a PDF's password may be sent over plain IPP.</summary>
	public bool AllowDocumentPasswordOverPlainIpp { get; set; }

	/// <summary>Gets or sets a value indicating whether a remembered address may be used without a UUID to check.</summary>
	public bool AllowRememberedAddressWithoutUuid { get; set; }

	/// <summary>Gets or sets a value indicating whether a Kerberos ticket goes with every request to printers over
	/// IPPS.</summary>
	public bool UseKerberos { get; set; }

	/// <summary>Gets or sets the Kerberos principal of every printer, or null for <c>HTTP/</c> and each one's host
	/// name.</summary>
	public string? KerberosPrincipal { get; set; }

	/// <summary>Gets or sets the user name sent to every printer over IPPS, or null for none.</summary>
	public string? SignInUserName { get; set; }

	/// <summary>Gets or sets the user names of particular printers.</summary>
	public IReadOnlyList<PrinterSignIn> PrinterSignIns { get; set; } = [];
}
