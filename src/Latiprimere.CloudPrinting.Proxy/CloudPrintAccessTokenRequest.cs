namespace Latiprimere.CloudPrinting.Proxy;

/// <summary>
/// What <see cref="CloudPrintProxyOptions.AccessTokenProvider"/> is asked for: a token for the cloud end.
/// </summary>
public sealed class CloudPrintAccessTokenRequest
{
	/// <summary>
	/// Initialises a new instance of the <see cref="CloudPrintAccessTokenRequest"/> class.
	/// </summary>
	/// <param name="server">The cloud end's address, as given in <see cref="CloudPrintProxyOptions.Server"/>.</param>
	/// <param name="isPreviousTokenRefused">Whether the cloud end refused the last token given for it.</param>
	/// <exception cref="ArgumentNullException"><paramref name="server"/> is <see langword="null"/>.</exception>
	public CloudPrintAccessTokenRequest(Uri server, bool isPreviousTokenRefused)
	{
		ArgumentNullException.ThrowIfNull(server);

		this.Server = server;
		this.IsPreviousTokenRefused = isPreviousTokenRefused;
	}

	/// <summary>
	/// Gets the cloud end's address, as given in <see cref="CloudPrintProxyOptions.Server"/>.
	/// </summary>
	public Uri Server { get; }

	/// <summary>
	/// Gets a value indicating whether the cloud end refused the last token given for it, as one that has expired or
	/// been revoked is. Get a new one then, rather than the same one from a cache.
	/// </summary>
	public bool IsPreviousTokenRefused { get; }
}
