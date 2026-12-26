namespace Latiprimere.Ipp.Connections;

/// <summary>
/// Reports a Kerberos token that <see cref="IppConnectionHandler"/> couldn't make, so the request wasn't sent.
/// <see cref="SharpIppClientAdapter"/> turns it into a <see cref="PrintAuthenticationException"/> with the same
/// message, but naming the address the caller gave, such as <c>ipp://</c>, rather than the request's <c>https://</c>.
/// </summary>
internal sealed class KerberosTokenException : Exception
{
	/// <summary>Writes the message for an address.</summary>
	private readonly Func<string, string> describe;

	/// <summary>
	/// Initialises a new instance of the <see cref="KerberosTokenException"/> class.
	/// </summary>
	/// <param name="describe">Says why no token was made, and what to do, for the address it's given.</param>
	/// <param name="requestUri">The request's address, without any user name or password, for the message.</param>
	/// <param name="innerException">The failure from the system's Kerberos, or <see langword="null"/> when it
	/// gave a status instead.</param>
	public KerberosTokenException(Func<string, string> describe, string requestUri, Exception? innerException)
		: base(describe(requestUri), innerException)
	{
		this.describe = describe;
	}

	/// <summary>
	/// Says why no token was made, and what to do, naming the given address.
	/// </summary>
	/// <param name="target">The address to name, as the caller gave it.</param>
	/// <returns>The message.</returns>
	public string Describe(string target)
	{
		return this.describe(target);
	}
}
