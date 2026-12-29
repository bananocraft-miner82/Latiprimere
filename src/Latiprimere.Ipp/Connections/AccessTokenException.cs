namespace Latiprimere.Ipp.Connections;

/// <summary>
/// Reports an access token that the application's provider couldn't give, or gave in a form that can't be sent, so the
/// request wasn't sent. <see cref="SharpIppClientAdapter"/> turns it into a <see cref="PrintAuthenticationException"/>.
/// </summary>
internal sealed class AccessTokenException : Exception
{
	private readonly Func<string, string> describe; // Writes the message for the address the caller gave

	/// <summary>
	/// Initialises a new instance of the <see cref="AccessTokenException"/> class.
	/// </summary>
	/// <param name="describe">Writes the message for an address. It never has the token in it.</param>
	/// <param name="requestUri">The request's URI, for this exception's own message.</param>
	/// <param name="innerException">The provider's own failure, or <see langword="null"/> when it gave a token that
	/// can't be sent.</param>
	public AccessTokenException(Func<string, string> describe, string requestUri, Exception? innerException)
		: base(describe(requestUri), innerException)
	{
		this.describe = describe;
	}

	/// <summary>
	/// Gets whether the provider itself failed, so that it may give a token later.
	/// </summary>
	public bool IsProviderFailure
	{
		get
		{
			return this.InnerException is not null;
		}
	}

	/// <summary>
	/// Writes the message for the address the caller gave.
	/// </summary>
	/// <param name="target">The address.</param>
	/// <returns>The message.</returns>
	public string Describe(string target)
	{
		return this.describe(target);
	}
}
