namespace Latiprimere.Ipp;

/// <summary>
/// What <see cref="IppNetworkOptions.AccessTokenProvider"/> is asked for: a token for one printer (ADR 0094).
/// </summary>
public sealed class IppAccessTokenRequest
{
	/// <summary>
	/// Initialises a new instance of the <see cref="IppAccessTokenRequest"/> class.
	/// </summary>
	/// <param name="printerUri">The printer's URI, as given in <see cref="IppNetworkOptions.PrinterUris"/>.</param>
	/// <param name="isPreviousTokenRefused">Whether the printer refused the last token given for it.</param>
	/// <exception cref="ArgumentNullException"><paramref name="printerUri"/> is <see langword="null"/>.</exception>
	public IppAccessTokenRequest(Uri printerUri, bool isPreviousTokenRefused)
	{
		ArgumentNullException.ThrowIfNull(printerUri);

		this.PrinterUri = printerUri;
		this.IsPreviousTokenRefused = isPreviousTokenRefused;
	}

	/// <summary>
	/// Gets the printer the token is for, as given in <see cref="IppNetworkOptions.PrinterUris"/>.
	/// </summary>
	public Uri PrinterUri { get; }

	/// <summary>
	/// Gets a value indicating whether the printer refused the last token given for it, as one that has expired or
	/// been revoked is. Get a new one then, rather than the same one from a cache.
	/// </summary>
	public bool IsPreviousTokenRefused { get; }
}
