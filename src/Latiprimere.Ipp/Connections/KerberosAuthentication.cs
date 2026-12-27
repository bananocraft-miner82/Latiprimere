using System.Net;
using System.Net.Security;
using Latiprimere.Ipp.Resources;

namespace Latiprimere.Ipp.Connections;

/// <summary>
/// Kerberos authentication, as <see cref="IppConnectionHandler"/> sends it: a fresh token with every request, for one
/// server principal and one identity (ADR 0086).
/// </summary>
internal sealed class KerberosAuthentication
{
	/// <summary>
	/// The HTTP authentication scheme the token goes in (RFC 4559).
	/// </summary>
	internal const string Scheme = "Negotiate";

	/// <summary>
	/// The service a principal named from an address has, as cupsd's <c>GSSServiceName</c> defaults to.
	/// </summary>
	private const string ServiceClass = "HTTP";

	/// <summary>
	/// The top-level name mDNS answers for, which no realm has principals in.
	/// </summary>
	private const string MulticastDnsSuffix = ".local";

	private readonly string? servicePrincipalName;   // The principal given, or null to name it from the address
	private readonly NetworkCredential? credentials; // The user name and password to get a ticket with, or null
	private readonly IKerberosTokenMaker tokenMaker; // Makes the tokens

	/// <summary>
	/// Initialises a new instance of the <see cref="KerberosAuthentication"/> class, with the system's Kerberos.
	/// </summary>
	/// <param name="options">The options, whose principal is read now.</param>
	/// <param name="credentials">The user name and password to get a ticket with, or <see langword="null"/> for
	/// the process's own identity.</param>
	public KerberosAuthentication(KerberosOptions options, NetworkCredential? credentials)
		: this(options?.ServicePrincipalName, credentials, NegotiateKerberosTokenMaker.Instance)
	{
		ArgumentNullException.ThrowIfNull(options);
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="KerberosAuthentication"/> class.
	/// </summary>
	/// <param name="servicePrincipalName">The server's principal, or <see langword="null"/> to name it from each
	/// request's address.</param>
	/// <param name="credentials">The user name and password to get a ticket with, or <see langword="null"/> for
	/// the process's own identity.</param>
	/// <param name="tokenMaker">Makes the tokens.</param>
	internal KerberosAuthentication(string? servicePrincipalName, NetworkCredential? credentials, IKerberosTokenMaker tokenMaker)
	{
		ArgumentNullException.ThrowIfNull(tokenMaker);

		this.servicePrincipalName = servicePrincipalName;
		this.credentials          = credentials;
		this.tokenMaker           = tokenMaker;
	}

	/// <summary>
	/// Checks a service principal given in <see cref="KerberosOptions.ServicePrincipalName"/>: a service and a host,
	/// with a <c>/</c> between them.
	/// </summary>
	/// <param name="servicePrincipalName">The principal.</param>
	/// <param name="parameterName">The parameter to name in the exception.</param>
	/// <exception cref="ArgumentException">It's empty or white space, or has no service or no host.</exception>
	internal static void ValidateServicePrincipalName(string servicePrincipalName, string parameterName)
	{
		ArgumentNullException.ThrowIfNull(servicePrincipalName);

		int slash = servicePrincipalName.IndexOf('/', StringComparison.Ordinal);
		bool isValid = !string.IsNullOrWhiteSpace(servicePrincipalName)
			&& servicePrincipalName.Trim().Length == servicePrincipalName.Length
			&& slash > 0
			&& slash < servicePrincipalName.Length - 1;

		if (!isValid)
		{
			throw new ArgumentException(ExceptionMessages.FormatKerberosPrincipalInvalid(servicePrincipalName), parameterName);
		}
	}

	/// <summary>
	/// Checks that a principal can be named for a server: one is given, or its address is a host name a realm can
	/// have a principal for.
	/// </summary>
	/// <param name="servicePrincipalName">The principal given, or <see langword="null"/>.</param>
	/// <param name="serverUri">The server's or the printer's address.</param>
	/// <param name="parameterName">The parameter to name in the exception.</param>
	/// <exception cref="ArgumentException">No principal is given, and the address is an IP address or a
	/// <c>.local</c> name.</exception>
	internal static void ValidateTarget(string? servicePrincipalName, Uri serverUri, string parameterName)
	{
		if (KerberosAuthentication.FindTargetProblem(servicePrincipalName, serverUri) is { } problem)
		{
			throw new ArgumentException(problem, parameterName);
		}
	}

	/// <summary>
	/// Says why no principal can be named for a server, if none can: none is given, and its address is an IP
	/// address or a <c>.local</c> name.
	/// </summary>
	/// <param name="servicePrincipalName">The principal given, or <see langword="null"/>.</param>
	/// <param name="serverUri">The server's or the printer's address.</param>
	/// <returns>The message, or <see langword="null"/> when a principal can be named.</returns>
	internal static string? FindTargetProblem(string? servicePrincipalName, Uri serverUri)
	{
		ArgumentNullException.ThrowIfNull(serverUri);

		if (servicePrincipalName is not null)
		{
			return null;
		}

		string server = IppConnectionSecurity.WithoutUserInfo(serverUri);

		if (KerberosAuthentication.IsAddress(serverUri))
		{
			return ExceptionMessages.FormatKerberosAddressHasNoPrincipal(server);
		}

		return KerberosAuthentication.IsMulticastDnsName(serverUri)
			? ExceptionMessages.FormatKerberosLocalNameHasNoPrincipal(server)
			: null;
	}

	/// <summary>
	/// Gets the realm the tickets are for, from the credentials' domain, or <see langword="null"/> when it isn't
	/// known: with the process's own ticket, or credentials without a domain, it's the system's default realm.
	/// </summary>
	internal string? Realm
	{
		get
		{
			return string.IsNullOrEmpty(this.credentials?.Domain) ? null : this.credentials.Domain;
		}
	}

	/// <summary>
	/// Checks whether a principal can be named for a request: one was given, or its host is a name a realm can have a
	/// principal for, not an IP address or a <c>.local</c> name.
	/// </summary>
	/// <param name="requestUri">The request's or the printer's address.</param>
	/// <returns><see langword="true"/> when a token can be asked for.</returns>
	internal bool CanName(Uri requestUri)
	{
		ArgumentNullException.ThrowIfNull(requestUri);

		return this.servicePrincipalName is not null
			|| !(KerberosAuthentication.IsAddress(requestUri) || KerberosAuthentication.IsMulticastDnsName(requestUri));
	}

	/// <summary>
	/// Gets the principal a request's token is for: the one given, or <c>HTTP/</c> and the request's host.
	/// </summary>
	/// <param name="requestUri">The request's address.</param>
	/// <returns>The principal.</returns>
	internal string GetServicePrincipalName(Uri requestUri)
	{
		ArgumentNullException.ThrowIfNull(requestUri);

		// Lower case, as host names in principals are, and as GSSAPI makes them when it names a server itself
		return this.servicePrincipalName ?? $"{KerberosAuthentication.ServiceClass}/{requestUri.IdnHost.TrimEnd('.').ToLowerInvariant()}";
	}

	/// <summary>
	/// Makes the token for one request.
	/// </summary>
	/// <param name="requestUri">The request's address, which names the principal unless one was given.</param>
	/// <returns>The token, base64-encoded for the <c>Authorization</c> header.</returns>
	/// <exception cref="KerberosTokenException">No token could be made: there is no ticket, the realm refused the
	/// password or doesn't know the principal, the ticket has expired, or the system has no GSSAPI library.</exception>
	internal string CreateToken(Uri requestUri)
	{
		ArgumentNullException.ThrowIfNull(requestUri);

		string principal = this.GetServicePrincipalName(requestUri);
		string target = IppConnectionSecurity.WithoutUserInfo(requestUri);
		NegotiateAuthenticationStatusCode status;
		byte[]? token;

		try
		{
			status = this.tokenMaker.MakeToken(principal, this.credentials, out token);
		}
		catch (Exception exception) when (KerberosAuthentication.IsLibraryMissing(exception))
		{
			// Once the library fails to load, it stays missing until the process ends (KB-1), so every request comes
			// here, and says the same
			throw new KerberosTokenException(_ => ExceptionMessages.KerberosLibraryMissing, target, exception);
		}

		if (status is NegotiateAuthenticationStatusCode.Completed or NegotiateAuthenticationStatusCode.ContinueNeeded
			&& token is { Length: > 0 })
		{
			return Convert.ToBase64String(token);
		}

		// The adapter names the address its caller gave, rather than this request's http or https one
		throw new KerberosTokenException(address => this.DescribeFailure(status, address, principal), target, innerException: null);
	}

	/// <summary>
	/// Checks whether an address's host is an IP address.
	/// </summary>
	/// <param name="uri">The address.</param>
	/// <returns><see langword="true"/> for an IPv4 or IPv6 address.</returns>
	private static bool IsAddress(Uri uri)
	{
		return uri.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6;
	}

	/// <summary>
	/// Checks whether an address's host is a <c>.local</c> name, which mDNS answers for and no realm has.
	/// </summary>
	/// <param name="uri">The address.</param>
	/// <returns><see langword="true"/> for a <c>.local</c> name.</returns>
	private static bool IsMulticastDnsName(Uri uri)
	{
		return uri.IdnHost.TrimEnd('.').EndsWith(KerberosAuthentication.MulticastDnsSuffix, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Checks whether a failure is the system's GSSAPI library not loading, however .NET reported it.
	/// </summary>
	/// <param name="exception">The failure.</param>
	/// <returns><see langword="true"/> when the library is missing.</returns>
	private static bool IsLibraryMissing(Exception exception)
	{
		for (Exception? current = exception; current is not null; current = current.InnerException)
		{
			if (current is DllNotFoundException)
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Says why no token was made, and what to do.
	/// </summary>
	/// <param name="status">What the system's Kerberos answered.</param>
	/// <param name="target">The address to name, without any user name or password.</param>
	/// <param name="principal">The server's principal.</param>
	/// <returns>The message.</returns>
	private string DescribeFailure(NegotiateAuthenticationStatusCode status, string target, string principal)
	{
		return status switch
		{
			// With a password: the realm refused it, or doesn't know the user. Without: there's no ticket (KB-1)
			NegotiateAuthenticationStatusCode.UnknownCredentials or NegotiateAuthenticationStatusCode.InvalidCredentials => this.credentials is null
				? ExceptionMessages.FormatKerberosNoTicket(target)
				: ExceptionMessages.FormatKerberosCredentialsRefused(target, this.credentials.UserName),
			NegotiateAuthenticationStatusCode.TargetUnknown => ExceptionMessages.FormatKerberosPrincipalUnknown(target, principal),
			NegotiateAuthenticationStatusCode.CredentialsExpired => ExceptionMessages.FormatKerberosTicketExpired(target),
			_ => ExceptionMessages.FormatKerberosTokenFailed(target, principal, status)
		};
	}
}
