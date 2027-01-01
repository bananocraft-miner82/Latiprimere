using System.Net;
using System.Net.Http.Headers;

namespace Latiprimere.Ipp.Tests.Fakes;

/// <summary>
/// A printer that takes one access token, and refuses any request without it.
/// </summary>
internal sealed class TokenCheckingHandler : HttpMessageHandler
{
	private readonly string acceptedToken; // The only token it takes
	private readonly bool refusesWithIpp;  // Whether it refuses with IPP's own status rather than HTTP 401

	/// <summary>
	/// Initialises a new instance of the <see cref="TokenCheckingHandler"/> class.
	/// </summary>
	/// <param name="acceptedToken">The only token it takes.</param>
	/// <param name="refusesWithIpp">Whether it refuses with <c>client-error-not-authenticated</c> in an HTTP 200
	/// answer, rather than with HTTP 401.</param>
	public TokenCheckingHandler(string acceptedToken, bool refusesWithIpp = false)
	{
		this.acceptedToken = acceptedToken;
		this.refusesWithIpp = refusesWithIpp;
	}

	/// <summary>
	/// Gets the authorization of each request, in order; <see langword="null"/> for one without.
	/// </summary>
	public List<AuthenticationHeaderValue?> Authorizations { get; } = [];

	/// <inheritdoc/>
	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		AuthenticationHeaderValue? authorization = request.Headers.Authorization;
		this.Authorizations.Add(authorization);

		if (request.Content is not null)
		{
			await request.Content.CopyToAsync(Stream.Null, cancellationToken).ConfigureAwait(false);
		}

		bool isAccepted = authorization?.Scheme == "Bearer" && authorization.Parameter == this.acceptedToken;
		bool isHttpRefusal = !isAccepted && !this.refusesWithIpp;

		// Version 1.1, successful-ok or client-error-not-authenticated, request 1, charset and language, end
		byte[] status = isAccepted ? [0x00, 0x00] : [0x04, 0x02];
		byte[] body = [1, 1, .. status, 0, 0, 0, 1, 1, 0x47, 0, 18, .. "attributes-charset"u8, 0, 5, .. "utf-8"u8, 0x48, 0, 27, .. "attributes-natural-language"u8, 0, 2, .. "en"u8, 3];

		ByteArrayContent content = new ByteArrayContent(isHttpRefusal ? [] : body);
		content.Headers.ContentType = new MediaTypeHeaderValue(isHttpRefusal ? "text/html" : "application/ipp");

		HttpResponseMessage response = new HttpResponseMessage(isHttpRefusal ? HttpStatusCode.Unauthorized : HttpStatusCode.OK) { Content = content };

		if (isHttpRefusal)
		{
			response.Headers.WwwAuthenticate.Add(new AuthenticationHeaderValue("Bearer"));
		}

		return response;
	}
}
