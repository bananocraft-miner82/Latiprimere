using System.Net;
using System.Net.Security;
using Latiprimere.Ipp.Resources;

namespace Latiprimere.Ipp.Connections;

/// <summary>
/// How IPP requests are protected: whether they travel over TLS, the user name and password sent with them, and how
/// the server's certificate is checked.
/// </summary>
internal sealed record IppConnectionSecurity
{
	/// <summary>
	/// Plain connections without credentials.
	/// </summary>
	public static readonly IppConnectionSecurity None = new IppConnectionSecurity();

	/// <summary>
	/// Gets a value indicating whether requests are sent over TLS (<c>https</c>), whatever scheme their URI names.
	/// </summary>
	public bool UseTls { get; init; }

	/// <summary>
	/// Gets the user name and password sent with every request, or <see langword="null"/> to send none.
	/// </summary>
	public NetworkCredential? Credentials { get; init; }

	/// <summary>
	/// Gets the check of the server's TLS certificate, or <see langword="null"/> for the standard check against the
	/// trusted certificate authorities and the host name.
	/// </summary>
	public RemoteCertificateValidationCallback? ServerCertificateValidationCallback { get; init; }

	/// <summary>
	/// Gets credentials for particular printers, by <c>host:port</c> in lower case (see <see cref="ToHostPort"/>), used
	/// in place of <see cref="Credentials"/> for requests to them; or <see langword="null"/> for none.
	/// </summary>
	public IReadOnlyDictionary<string, NetworkCredential>? PrinterCredentials { get; init; }

	/// <summary>
	/// Gets a value indicating whether credentials are sent only over TLS, as direct IPP does (ADR 0037); CUPS sends
	/// them as <c>CupsOptions.Encryption</c> says.
	/// </summary>
	public bool SendsCredentialsOnlyOverTls { get; init; }

	/// <summary>
	/// Gets a value indicating whether every request must travel over TLS, so one that wouldn't is refused before it
	/// is sent (<c>IppNetworkOptions.RequireEncryption</c>, ADR 0058).
	/// </summary>
	public bool RequiresTls { get; init; }

	/// <summary>
	/// Gets the Kerberos authentication to send with requests to every server or printer it can name a principal for,
	/// in place of <see cref="Credentials"/>, or <see langword="null"/> for none (ADR 0086). Its own user name and
	/// password, if any, get a ticket and are never sent, so <see cref="Credentials"/> stays <see langword="null"/>
	/// beside it.
	/// </summary>
	public KerberosAuthentication? Kerberos { get; init; }

	/// <summary>
	/// Gets the hosts <see cref="Kerberos"/> is kept to, lower case, or <see langword="null"/> for any it can name a
	/// principal for. Direct IPP keeps a shared principal to the printers the application named.
	/// </summary>
	public IReadOnlySet<string>? KerberosHosts { get; init; }

	/// <summary>
	/// Gets the Kerberos authentication of particular printers, by host and port (<see cref="ToHostPort"/>), or
	/// <see langword="null"/> for none. A printer here isn't in <see cref="PrinterCredentials"/>: its user name and
	/// password, if any, are inside it.
	/// </summary>
	public IReadOnlyDictionary<string, KerberosAuthentication>? PrinterKerberos { get; init; }

	/// <summary>
	/// Gets the option that turns Kerberos on, such as <c>CupsOptions.Kerberos</c>, for messages, or
	/// <see langword="null"/> where Kerberos can't be turned on, as for the Windows route. When set, a server that
	/// asks for Kerberos and isn't sent a token is reported as such (ADR 0086).
	/// </summary>
	public string? KerberosOptionName { get; init; }

	/// <summary>
	/// Gets the option that gives particular printers Kerberos, such as <c>IppNetworkOptions.PrinterKerberos</c>, for
	/// messages, or <see langword="null"/> where there is none, as for CUPS. When set, a printer that asks for Kerberos
	/// while it's on but sends that printer nothing is told to have an entry there (ADR 0086).
	/// </summary>
	public string? PrinterKerberosOptionName { get; init; }

	/// <summary>
	/// Gets the access tokens to send to the printers the application named, or <see langword="null"/> for none
	/// (ADR 0094). A printer with credentials or Kerberos of its own gets those instead.
	/// </summary>
	public AccessTokenAuthentication? AccessTokens { get; init; }

	/// <summary>
	/// Gets the option that turns access tokens on, for messages, or <see langword="null"/> where they can't be turned
	/// on, as for CUPS and the Windows route.
	/// </summary>
	public string? AccessTokenOptionName { get; init; }

	/// <summary>
	/// Gets a value indicating whether Kerberos is on, for every server or printer it can name, or for some.
	/// </summary>
	public bool HasKerberos
	{
		get
		{
			return this.Kerberos is not null || this.PrinterKerberos is { Count: > 0 };
		}
	}

	/// <summary>
	/// Gets a value indicating whether requests need <see cref="IppConnectionHandler"/>: for TLS, credentials,
	/// Kerberos, or the check that they are encrypted.
	/// </summary>
	public bool NeedsHandler
	{
		get
		{
			return this.UseTls
				|| this.RequiresTls
				|| this.HasCredentials
				|| this.HasKerberos
				|| this.AccessTokens is not null
				|| this.KerberosOptionName is not null;
		}
	}

	/// <summary>
	/// Gets a value indicating whether any credentials are configured.
	/// </summary>
	public bool HasCredentials
	{
		get
		{
			return this.Credentials is not null || this.PrinterCredentials is { Count: > 0 };
		}
	}

	/// <summary>
	/// Creates the security direct IPP uses for printers (ADR 0037): certificates checked by the trust, credentials
	/// for all printers or for particular ones, sent only over TLS. Used for printers printed to directly, and for
	/// Windows queues sent to their IPP printers.
	/// </summary>
	/// <param name="credentials">The credentials for every printer, or <see langword="null"/>.</param>
	/// <param name="printerCredentials">Credentials for particular printers, by printer URI, already checked with
	/// <see cref="IsPrinterCredentialsUri"/> and <see cref="BasicAuthentication.ValidateCredentials"/>.</param>
	/// <param name="trust">The check of printers' certificates.</param>
	/// <returns>The security.</returns>
	public static IppConnectionSecurity CreateForPrinters
	(
		NetworkCredential?                                credentials,
		IEnumerable<KeyValuePair<Uri, NetworkCredential>> printerCredentials,
		CertificateTrust                               trust
	)
	{
		ArgumentNullException.ThrowIfNull(printerCredentials);
		ArgumentNullException.ThrowIfNull(trust);

		Dictionary<string, NetworkCredential> byHostPort = new Dictionary<string, NetworkCredential>(StringComparer.Ordinal);

		foreach (KeyValuePair<Uri, NetworkCredential> printer in printerCredentials)
		{
			byHostPort[IppConnectionSecurity.ToHostPort(printer.Key)] = printer.Value;
		}

		return new IppConnectionSecurity
		{
			Credentials                         = credentials,
			PrinterCredentials                  = byHostPort,
			SendsCredentialsOnlyOverTls         = true,
			ServerCertificateValidationCallback = trust.Validate
		};
	}

	/// <summary>
	/// Refuses configured printer URIs that carry a user name or password, as in <c>ipp://ann:secret@host/</c>.
	/// Latiprimere never sends them, as credentials go only as configured (ADR 0037), and they would otherwise show
	/// wherever the printer is named: its ID, messages and logs.
	/// </summary>
	/// <param name="uris">The URIs.</param>
	/// <param name="optionName">The option they're in, for the message, such as <c>IppNetworkOptions.PrinterUris</c>.</param>
	/// <param name="credentialsOptionName">The option for printers' credentials, for the message.</param>
	/// <param name="parameterName">The parameter the options came in.</param>
	/// <exception cref="ArgumentException">A URI has a user name or password. The message names it without them.</exception>
	public static void ThrowIfAnyHasUserInfo(IEnumerable<Uri?> uris, string optionName, string credentialsOptionName, string parameterName)
	{
		ArgumentNullException.ThrowIfNull(uris);

		foreach (Uri? uri in uris)
		{
			if (uri is { IsAbsoluteUri: true } && uri.UserInfo.Length > 0)
			{
				string message = Resources.ExceptionMessages.FormatIppPrinterUriHasUserInfo
				(
					IppConnectionSecurity.WithoutUserInfo(uri),
					optionName,
					credentialsOptionName
				);

				throw new ArgumentException(message, parameterName);
			}
		}
	}

	/// <summary>
	/// Writes a URI without any user name or password it carries, for messages and logs.
	/// </summary>
	/// <param name="uri">The URI.</param>
	/// <returns>The URI's text without its user information.</returns>
	public static string WithoutUserInfo(Uri uri)
	{
		ArgumentNullException.ThrowIfNull(uri);

		return uri.IsAbsoluteUri && uri.UserInfo.Length > 0
			? uri.GetComponents(UriComponents.AbsoluteUri & ~UriComponents.UserInfo, UriFormat.UriEscaped)
			: uri.ToString();
	}

	/// <summary>
	/// Checks a key of a printer credentials dictionary is an absolute <c>ipp</c> or <c>ipps</c> URI.
	/// </summary>
	/// <param name="uri">The key.</param>
	/// <returns>Whether it is.</returns>
	public static bool IsPrinterCredentialsUri(Uri? uri)
	{
		return uri is { IsAbsoluteUri: true, Scheme: "ipp" or "ipps" };
	}

	/// <summary>
	/// Makes the key of <see cref="PrinterCredentials"/> for a URI: its host, without IPv6 brackets, and port, in
	/// lower case. An <c>ipp</c> or <c>ipps</c> URI without a port has IPP's 631.
	/// </summary>
	/// <param name="uri">An absolute <c>ipp</c>, <c>ipps</c>, <c>http</c> or <c>https</c> URI.</param>
	/// <returns>The key, such as <c>192.168.1.20:631</c>.</returns>
	public static string ToHostPort(Uri uri)
	{
		ArgumentNullException.ThrowIfNull(uri);

		const int ippPort = 631; // The default port of both ipp and ipps (RFC 8010, RFC 7472)
		int port = uri.Port >= 0 ? uri.Port : ippPort;

		return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{uri.IdnHost.Trim('[', ']').ToLowerInvariant()}:{port}");
	}

	/// <summary>
	/// Finds the credentials configured for a URI, whether or not they would be sent over its scheme.
	/// </summary>
	/// <param name="uri">The printer's or the request's URI.</param>
	/// <returns>Its own credentials, else <see cref="Credentials"/>, else <see langword="null"/>.</returns>
	public NetworkCredential? FindCredentials(Uri uri)
	{
		ArgumentNullException.ThrowIfNull(uri);

		// A printer Kerberos is on for is sent no password: its user name and password, if any, get its ticket
		if (this.PrinterKerberos?.ContainsKey(IppConnectionSecurity.ToHostPort(uri)) == true)
		{
			return null;
		}

		return this.PrinterCredentials?.GetValueOrDefault(IppConnectionSecurity.ToHostPort(uri)) ?? this.Credentials;
	}

	/// <summary>
	/// Finds the Kerberos authentication for a printer or server: its own in <see cref="PrinterKerberos"/>; none if it
	/// has credentials of its own; otherwise <see cref="Kerberos"/>, where that can name its principal and isn't
	/// kept to other hosts (ADR 0086).
	/// </summary>
	/// <param name="uri">The printer's or the request's URI.</param>
	/// <returns>The authentication, or <see langword="null"/> for none.</returns>
	public KerberosAuthentication? FindKerberos(Uri uri)
	{
		ArgumentNullException.ThrowIfNull(uri);

		string hostPort = IppConnectionSecurity.ToHostPort(uri);

		if (this.PrinterKerberos?.GetValueOrDefault(hostPort) is { } printer)
		{
			return printer;
		}

		if (this.Kerberos is null || this.PrinterCredentials?.ContainsKey(hostPort) == true || !this.Kerberos.CanName(uri))
		{
			return null;
		}

		return this.KerberosHosts is null || this.KerberosHosts.Contains(uri.IdnHost.TrimEnd('.').ToLowerInvariant())
			? this.Kerberos
			: null;
	}

	/// <summary>
	/// Says why a server or printer that asks only for Kerberos was sent no token, for a refusal: Kerberos is off, or
	/// it's on and can't name a principal for this printer, or keeps the principal it was given to other printers.
	/// </summary>
	/// <param name="target">The printer's or server's address, as the caller gave it.</param>
	/// <returns>The message, naming the option to set.</returns>
	public string DescribeKerberosNotSent(string target)
	{
		return this.HasKerberos && this.PrinterKerberosOptionName is { } printerOption
			? ExceptionMessages.FormatIppKerberosNotForPrinter(target, printerOption)
			: ExceptionMessages.FormatIppKerberosNotOn(target, this.KerberosOptionName ?? string.Empty);
	}

	/// <summary>
	/// Finds the Kerberos authentication to send with a request: <see cref="FindKerberos"/>, unless credentials are
	/// kept to TLS and the request isn't encrypted, as a token could be used once by anyone who sees it (ADR 0086).
	/// </summary>
	/// <param name="uri">The printer's or the request's URI.</param>
	/// <returns>The authentication, or <see langword="null"/> to send no token.</returns>
	public KerberosAuthentication? FindKerberosToSend(Uri uri)
	{
		ArgumentNullException.ThrowIfNull(uri);

		bool isEncrypted = this.UseTls || uri.Scheme is "https" or "ipps";

		return this.SendsCredentialsOnlyOverTls && !isEncrypted ? null : this.FindKerberos(uri);
	}

	/// <summary>
	/// Finds the access tokens for a printer: none if it has credentials or Kerberos of its own, or if the application
	/// didn't name it (ADR 0094).
	/// </summary>
	/// <param name="uri">The printer's or the request's URI.</param>
	/// <returns>The tokens, or <see langword="null"/> for none.</returns>
	public AccessTokenAuthentication? FindAccessTokens(Uri uri)
	{
		ArgumentNullException.ThrowIfNull(uri);

		string hostPort = IppConnectionSecurity.ToHostPort(uri);

		return this.PrinterCredentials?.ContainsKey(hostPort) == true || this.PrinterKerberos?.ContainsKey(hostPort) == true || this.AccessTokens?.Covers(uri) != true
			? null
			: this.AccessTokens;
	}

	/// <summary>
	/// Finds the access tokens to send with a request: <see cref="FindAccessTokens"/>, unless it isn't encrypted. A
	/// bearer token can be used by anyone who sees it, so there is no option to send one in clear text.
	/// </summary>
	/// <param name="uri">The printer's or the request's URI.</param>
	/// <returns>The tokens, or <see langword="null"/> to send none.</returns>
	public AccessTokenAuthentication? FindAccessTokensToSend(Uri uri)
	{
		ArgumentNullException.ThrowIfNull(uri);

		return this.UseTls || uri.Scheme is "https" or "ipps" ? this.FindAccessTokens(uri) : null;
	}

	/// <summary>
	/// Finds the credentials to send with a request: <see cref="FindCredentials"/>, unless they are kept to TLS and
	/// the request isn't encrypted.
	/// </summary>
	/// <param name="uri">The printer's or the request's URI.</param>
	/// <returns>The credentials, or <see langword="null"/> to send none.</returns>
	public NetworkCredential? FindCredentialsToSend(Uri uri)
	{
		ArgumentNullException.ThrowIfNull(uri);

		bool isEncrypted = this.UseTls || uri.Scheme is "https" or "ipps";

		return this.SendsCredentialsOnlyOverTls && !isEncrypted ? null : this.FindCredentials(uri);
	}
}
