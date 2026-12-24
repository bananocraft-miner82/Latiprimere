using System.Net;
using System.Net.Http.Headers;
using Latiprimere.Ipp.Resources;

namespace Latiprimere.Ipp.Connections;

/// <summary>
/// Protects each IPP request: sends it over TLS when asked, and adds the user name and password, or a Kerberos
/// token, to it.
/// </summary>
/// <remarks>
/// <para>
/// SharpIppNext sends <c>ipp</c> URIs over plain HTTP. CUPS also accepts TLS on its IPP port, but it can't ask for
/// it in a way .NET understands: it answers HTTP 426 and expects the connection to be upgraded in place, which .NET
/// doesn't do. So TLS is chosen up front, by rewriting the request URI from <c>http</c> to <c>https</c> on the same
/// port. The <c>printer-uri</c> inside the IPP request is unchanged.
/// </para>
/// <para>
/// Credentials are sent with every request, as HTTP Basic authentication, rather than in answer to a challenge.
/// CUPS checks a job's permissions only after receiving the whole document, so answering a challenge would mean
/// sending the document twice; and a document read from a stream that can't seek can't be sent twice at all.
/// </para>
/// <para>
/// Kerberos goes the same way: a fresh token with every request, in <c>Authorization: Negotiate</c>, as a server's
/// replay cache takes each token only once (ADR 0086). It takes the place of Basic: the two are never sent together.
/// </para>
/// </remarks>
internal sealed class IppConnectionHandler : DelegatingHandler
{
	private readonly IppConnectionSecurity security; // How to protect requests

	/// <summary>
	/// Initialises a new instance of the <see cref="IppConnectionHandler"/> class.
	/// </summary>
	/// <param name="security">How to protect requests.</param>
	/// <param name="innerHandler">The handler that sends the requests.</param>
	/// <exception cref="ArgumentNullException"><paramref name="security"/> or <paramref name="innerHandler"/> is
	/// <see langword="null"/>.</exception>
	public IppConnectionHandler(IppConnectionSecurity security, HttpMessageHandler innerHandler)
		: base(innerHandler)
	{
		ArgumentNullException.ThrowIfNull(security);
		ArgumentNullException.ThrowIfNull(innerHandler);

		this.security = security;
	}

	/// <summary>
	/// Protects the request, then sends it.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>The response.</returns>
	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);

		if (this.security.UseTls && request.RequestUri is not null && request.RequestUri.Scheme == Uri.UriSchemeHttp)
		{
			request.RequestUri = IppConnectionHandler.ToHttps(request.RequestUri);
		}

		// The last check before anything is sent: lookups already refuse plain addresses when encryption is required,
		// so this catches only a path that missed it (ADR 0058)
		if (this.security.RequiresTls && request.RequestUri?.Scheme != Uri.UriSchemeHttps)
		{
			throw new PrintException(ExceptionMessages.FormatIppPlainRequestRefused(request.RequestUri?.ToString() ?? string.Empty));
		}

		// A Kerberos token, or the printer's own credentials, or those for all; for direct IPP, only over TLS (ADR 0037,
		// ADR 0086). A token that can't be made stops the request here, before the document is read
		AuthenticationHeaderValue? authorization = request.RequestUri is null
			? null
			: this.CreateAuthorization(request.RequestUri);

		if (authorization is not null)
		{
			request.Headers.Authorization = authorization;
		}

		HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

		// A server that asks only for Kerberos, and wasn't sent a token, is told apart from one that wants a password,
		// so the error can name the option to set. SharpIppNext keeps only the status of a refusal, not its headers
		if (this.security.KerberosOptionName is not null
			&& response.StatusCode == HttpStatusCode.Unauthorized
			&& authorization?.Scheme != KerberosAuthentication.Scheme
			&& IppConnectionHandler.AsksOnlyForKerberos(response))
		{
			response.Dispose();

			throw new HttpRequestException
			(
				HttpRequestError.Unknown,
				this.security.DescribeKerberosNotSent(request.RequestUri?.ToString() ?? string.Empty),
				new KerberosChallengeException(),
				HttpStatusCode.Unauthorized
			);
		}

		return response;
	}

	/// <summary>
	/// Checks whether a refusal asks for Kerberos (<c>Negotiate</c>) and not for a password (<c>Basic</c>).
	/// </summary>
	/// <param name="response">The 401 response.</param>
	/// <returns><see langword="true"/> when Kerberos is all it asks for.</returns>
	private static bool AsksOnlyForKerberos(HttpResponseMessage response)
	{
		bool asksForKerberos = false;

		foreach (AuthenticationHeaderValue challenge in response.Headers.WwwAuthenticate)
		{
			if (string.Equals(challenge.Scheme, BasicAuthentication.Scheme, StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}

			asksForKerberos |= string.Equals(challenge.Scheme, KerberosAuthentication.Scheme, StringComparison.OrdinalIgnoreCase);
		}

		return asksForKerberos;
	}

	/// <summary>
	/// Creates the authorization header for a request: a Kerberos token when Kerberos is on, otherwise Basic.
	/// </summary>
	/// <param name="requestUri">The request's URI.</param>
	/// <returns>The header, or <see langword="null"/> to send none.</returns>
	/// <exception cref="KerberosTokenException">Kerberos is on, and no token could be made.</exception>
	private AuthenticationHeaderValue? CreateAuthorization(Uri requestUri)
	{
		if (this.security.FindKerberos(requestUri) is not null)
		{
			// Never Basic beside it, even where the token is withheld: the user name and password are for the ticket
			KerberosAuthentication? kerberos = this.security.FindKerberosToSend(requestUri);

			return kerberos is null
				? null
				: new AuthenticationHeaderValue(KerberosAuthentication.Scheme, kerberos.CreateToken(requestUri));
		}

		NetworkCredential? credentials = this.security.FindCredentialsToSend(requestUri);

		return BasicAuthentication.CreateHeader(credentials);
	}

	/// <summary>
	/// Rewrites an <c>http</c> URI to <c>https</c>, keeping its port.
	/// </summary>
	/// <param name="uri">The URI.</param>
	/// <returns>The <c>https</c> URI.</returns>
	private static Uri ToHttps(Uri uri)
	{
		// An implied port 80 becomes an implied 443; SharpIppNext always names IPP's port 631 explicitly
		UriBuilder builder = new UriBuilder(uri)
		{
			Scheme = Uri.UriSchemeHttps,
			Port   = uri.IsDefaultPort ? -1 : uri.Port
		};

		return builder.Uri;
	}
}
