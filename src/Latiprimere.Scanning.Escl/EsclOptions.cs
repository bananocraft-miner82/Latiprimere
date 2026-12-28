using System.Net;
using System.Net.Security;

namespace Latiprimere.Scanning.Escl;

/// <summary>
/// Configures scanning from network scanners with eSCL.
/// </summary>
public sealed class EsclOptions
{
	/// <summary>
	/// The default time spent listening for scanner announcements: 2 seconds.
	/// </summary>
	public static readonly TimeSpan DefaultDiscoveryDuration = TimeSpan.FromSeconds(2);

	/// <summary>
	/// The default longest wait for a connection to a scanner to open: 10 seconds.
	/// </summary>
	public static readonly TimeSpan DefaultConnectTimeout = TcpHttpHandler.DefaultConnectTimeout;

	/// <summary>
	/// The default longest a scanner may go without sending anything of a page: 5 minutes.
	/// </summary>
	public static readonly TimeSpan DefaultPageTimeout = TimeSpan.FromMinutes(5);

	private TimeSpan discoveryDuration = EsclOptions.DefaultDiscoveryDuration; // Backs DiscoveryDuration
	private TimeSpan connectTimeout = EsclOptions.DefaultConnectTimeout;       // Backs ConnectTimeout
	private TimeSpan pageTimeout = EsclOptions.DefaultPageTimeout;             // Backs PageTimeout

	/// <summary>
	/// Gets or sets a value indicating whether to find scanners on the local network with DNS-SD (Bonjour/mDNS) when
	/// listing scanners. Defaults to <see langword="true"/>. Looking up a scanner by its name identifier
	/// (<c>escl:dnssd:</c>) may search the network whatever this setting.
	/// </summary>
	public bool EnableDiscovery { get; set; } = true;

	/// <summary>
	/// Gets or sets how long to listen for scanner announcements each time scanners are listed. A lookup by name that
	/// has to search the network waits at most this long, and usually much less, as it stops when the scanner answers.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The value is negative, or is longer than about 24 days.</exception>
	public TimeSpan DiscoveryDuration
	{
		get
		{
			return this.discoveryDuration;
		}

		set
		{
			// Task.Delay, which times the listening, refuses negative times and anything longer
			ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
			ArgumentOutOfRangeException.ThrowIfGreaterThan(value, TimeSpan.FromMilliseconds(int.MaxValue));
			this.discoveryDuration = value;
		}
	}

	/// <summary>
	/// Gets the URIs of scanners to list even if they don't announce themselves, such as
	/// <c>http://192.168.1.20/eSCL</c>. Without a path, <c>/eSCL</c> is used, as scanners nearly always do.
	/// </summary>
	public IList<Uri> ScannerUris { get; } = new List<Uri>();

	/// <summary>
	/// Gets or sets a value indicating whether a scanner identifier may name any URI (<c>escl:http://host/path</c>),
	/// not only one in <see cref="ScannerUris"/> or of a scanner found on the network. Defaults to
	/// <see langword="false"/>.
	/// </summary>
	/// <remarks>
	/// Looking a scanner up by URI connects to whatever host and port the URI names. When identifiers can come from
	/// outside the application, such as from a web request, allowing any URI would let others make it connect to
	/// internal services (server-side request forgery). Turn this on only when every identifier the application looks
	/// up is trusted. Otherwise a lookup of an unlisted URI finds no scanner, without connecting.
	/// </remarks>
	public bool AllowAnyScannerUri { get; set; }

	/// <summary>
	/// Gets or sets the longest wait for a connection to a scanner to open. Defaults to
	/// <see cref="DefaultConnectTimeout"/>. When it runs out, the operation fails with
	/// <see cref="ScannerUnreachableException"/>.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The value is not positive, or is longer than about 24 days.</exception>
	public TimeSpan ConnectTimeout
	{
		get
		{
			return this.connectTimeout;
		}

		set
		{
			TcpHttpHandler.ValidateConnectTimeout(value);
			this.connectTimeout = value;
		}
	}

	/// <summary>
	/// Gets or sets the longest a scanner may go without sending anything of a page: until the page starts, and then
	/// between one piece of it and the next. Defaults to <see cref="DefaultPageTimeout"/>.
	/// </summary>
	/// <remarks>
	/// It limits a lack of progress, not the whole scan. Allow for a scanner that warms up first, and for a page at its
	/// highest resolution, which many scan whole before sending any of it. When it runs out, reading the scan fails
	/// with a <see cref="ScanException"/>.
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value is not positive, or is longer than about 24 days.</exception>
	public TimeSpan PageTimeout
	{
		get
		{
			return this.pageTimeout;
		}

		set
		{
			StallWatch.ValidateStallTimeout(value);
			this.pageTimeout = value;
		}
	}

	/// <summary>
	/// Gets the SHA-256 fingerprints of scanner certificates to trust over HTTPS, in hexadecimal, with or without colons
	/// between the bytes, such as <c>3A:7F:...</c>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Scanners nearly always present a certificate they made themselves, which no computer trusts, so a scanner's HTTPS
	/// address is refused until its certificate is trusted. The <see cref="ScanCertificateException"/> for a refused
	/// certificate gives its fingerprint; check it against the one the scanner's web page shows before adding it.
	/// </para>
	/// <para>
	/// Once a certificate is pinned, or <see cref="ServerCertificateValidationCallback"/> is set, a scanner found on the
	/// network that announces both addresses is reached over HTTPS, and over plain HTTP only if that can't be opened and
	/// it hasn't been reached over HTTPS before. Set <see cref="RequireEncryption"/> to never use plain HTTP.
	/// </para>
	/// <para>
	/// A certificate pinned here is trusted at any address. To trust one only at one scanner's address, pin it in
	/// <see cref="ScannerCertificateFingerprints"/> instead.
	/// </para>
	/// </remarks>
	public IList<string> TrustedCertificateFingerprints { get; } = new List<string>();

	/// <summary>
	/// Gets the SHA-256 fingerprints of scanner certificates to trust only at one scanner's address, by scanner URI, such
	/// as <c>https://192.168.1.20/eSCL</c>. They are matched by the URI's host, and written as in
	/// <see cref="TrustedCertificateFingerprints"/>.
	/// </summary>
	public IDictionary<Uri, string> ScannerCertificateFingerprints { get; } = new Dictionary<Uri, string>();

	/// <summary>
	/// Gets or sets the check of a scanner's certificate that neither the system trusts nor
	/// <see cref="TrustedCertificateFingerprints"/> pins, or <see langword="null"/>, the default, to refuse it.
	/// </summary>
	/// <remarks>
	/// Return <see langword="true"/> only for a certificate you have checked, for example by its fingerprint: anyone able
	/// to intercept the connection could otherwise read the scans and any password.
	/// </remarks>
	public RemoteCertificateValidationCallback? ServerCertificateValidationCallback { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether every request goes over an encrypted connection (HTTPS), never plain HTTP.
	/// Defaults to <see langword="false"/>.
	/// </summary>
	/// <remarks>
	/// When <see langword="true"/>, a scanner found on the network is reached only at its HTTPS address: one that
	/// announces none, or whose certificate isn't trusted, is refused with a <see cref="ScanException"/>. Over plain
	/// HTTP, anyone able to watch the network can read the scans. Looking up an <c>http://</c> URI is refused the same
	/// way, without connecting, and one in <see cref="ScannerUris"/> throws <see cref="ArgumentException"/> when the scan
	/// system is created.
	/// </remarks>
	public bool RequireEncryption { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether a scanner found on the network may be reached over plain HTTP after it has
	/// been reached over HTTPS, when its HTTPS address stops working. Defaults to <see langword="false"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// By default, once a scanner found on the network has been reached over HTTPS, while a certificate is pinned or
	/// <see cref="ServerCertificateValidationCallback"/> is set, it is refused rather than reached over plain HTTP: a
	/// device on the network could be blocking its HTTPS address, or answering in its place, to read the scans.
	/// </para>
	/// <para>
	/// Which scanners were reached over HTTPS is remembered only while the application runs. To be sure from the start,
	/// set <see cref="RequireEncryption"/>, which this has no effect on.
	/// </para>
	/// </remarks>
	public bool AllowPlainHttpAfterHttps { get; set; }

	/// <summary>
	/// Gets or sets the user name and password sent to every scanner over HTTPS, or <see langword="null"/>, the default,
	/// to send none. <see cref="ScannerCredentials"/> overrides it for particular scanners.
	/// </summary>
	/// <remarks>
	/// <para>
	/// They are sent with every request, as HTTP Basic authentication, and only over HTTPS, never in clear text. A scanner
	/// that asks for a password over plain HTTP is refused with a <see cref="ScanAuthenticationException"/>. The
	/// <see cref="NetworkCredential.Domain"/> is not used.
	/// </para>
	/// <para>
	/// While they are set, a certificate the system trusts is enough only for scanners in <see cref="ScannerUris"/> or
	/// <see cref="ScannerCredentials"/>: anyone on the network can announce a scanner at a host with a certificate from a
	/// public authority, so the certificate of one found on the network must be pinned or accepted by
	/// <see cref="ServerCertificateValidationCallback"/>. To keep a password to one scanner, use
	/// <see cref="ScannerCredentials"/>.
	/// </para>
	/// </remarks>
	public NetworkCredential? Credentials { get; set; }

	/// <summary>
	/// Gets the user names and passwords of particular scanners, by scanner URI, such as
	/// <c>https://192.168.1.20/eSCL</c>. They are matched by host and port, and sent only over HTTPS, as
	/// <see cref="Credentials"/> are.
	/// </summary>
	public IDictionary<Uri, NetworkCredential> ScannerCredentials { get; } = new Dictionary<Uri, NetworkCredential>();
}
