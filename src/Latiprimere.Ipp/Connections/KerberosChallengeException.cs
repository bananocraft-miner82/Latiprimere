namespace Latiprimere.Ipp.Connections;

/// <summary>
/// Marks a refusal from a server that asked only for Kerberos, and wasn't sent a token, as
/// <see cref="IppConnectionHandler"/> saw it in the response's <c>WWW-Authenticate</c>. SharpIppNext keeps only a
/// refusal's status, so this is how <see cref="SharpIppClientAdapter"/> can say which option to set (ADR 0086).
/// </summary>
internal sealed class KerberosChallengeException : Exception
{
	/// <summary>
	/// Initialises a new instance of the <see cref="KerberosChallengeException"/> class.
	/// </summary>
	public KerberosChallengeException()
		: base("The server asked only for Kerberos, and no token was sent.")
	{
	}
}
