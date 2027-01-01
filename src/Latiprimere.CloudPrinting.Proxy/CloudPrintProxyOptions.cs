namespace Latiprimere.CloudPrinting.Proxy;

/// <summary>
/// What an office shares with its cloud end, and how it signs in there (ADR 0094).
/// </summary>
public sealed class CloudPrintProxyOptions
{
	/// <summary>
	/// Gets or sets the address the cloud end takes offices at, such as <c>https://print.example.com/ipp/print</c>:
	/// where the application maps <c>MapLatiprimereCloudPrintOffices</c>. It must be <c>https</c>; <c>http</c> is taken only
	/// for this computer, to try things out.
	/// </summary>
	public Uri? Server { get; set; }

	/// <summary>
	/// Gets or sets the office's name at the cloud end, sent with <see cref="Secret"/>.
	/// </summary>
	public string OfficeId { get; set; } = string.Empty;

	/// <summary>
	/// Gets or sets the office's secret at the cloud end. Read it from where the application keeps secrets, not from
	/// its code.
	/// </summary>
	public string Secret { get; set; } = string.Empty;

	/// <summary>
	/// Gets or sets a function that gives an OAuth access token to sign in with, instead of <see cref="OfficeId"/> and
	/// <see cref="Secret"/>. It is called for every request, so it should keep a token for as long as it lasts, and
	/// give a new one when told that the last was refused. Latiprimere never stores or logs a token.
	/// </summary>
	public Func<CloudPrintAccessTokenRequest, CancellationToken, ValueTask<string?>>? AccessTokenProvider { get; set; }

	/// <summary>
	/// Gets the printers to share: the name each has in the cloud, and its ID here, as
	/// <see cref="IPrinterCatalog"/> knows it. The cloud end can print to these and no others, and isn't told their
	/// IDs. A name is 1 to 64 lower case letters, digits, hyphens, underscores and full stops, beginning and ending
	/// with a letter or digit.
	/// </summary>
	public IDictionary<string, string> Printers { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

	/// <summary>
	/// Gets the names, from <see cref="Printers"/>, of the printers that also take raw documents: ones in the printer's
	/// own language, such as ZPL for a label printer. There are none unless they are added, as whoever controls the
	/// cloud end can then send the printer any command, including ones that change its settings. A CUPS queue without a
	/// driver, a raw queue, passes on whatever it gets, so it takes nothing from the cloud unless it is added here.
	/// </summary>
	public IList<string> RawPrinters { get; } = new List<string>();

	/// <summary>
	/// Gets or sets the folder jobs are kept in from when they are collected until they are printed. Only one proxy can
	/// use it at a time. Documents are in it, readable by the account the application runs under and by
	/// administrators. Keep it between restarts: without it, jobs that were collected can't be followed.
	/// </summary>
	public string Directory { get; set; } = string.Empty;

	/// <summary>
	/// Gets or sets how long a collected job is tried for while its printer can't be reached. 24 hours by default, on
	/// top of the time it waited in the cloud.
	/// </summary>
	public TimeSpan RetryFor { get; set; } = TimeSpan.FromHours(24);

	/// <summary>
	/// Gets or sets the largest document to collect, in bytes: 512 MB by default. A job with a larger one is refused.
	/// </summary>
	public long MaxDocumentBytes { get; set; } = 512L * 1024 * 1024;

	/// <summary>
	/// Gets the SHA-256 fingerprints of certificates to trust at the cloud end besides those the system trusts, in
	/// hexadecimal, with or without colons, such as that of a certificate made by its owner.
	/// </summary>
	public IList<string> TrustedCertificateFingerprints { get; } = new List<string>();
}
