namespace Latiprimere.Ipp.Connections;

/// <summary>
/// Marks a refusal from a printer that asked only for an access token, and wasn't sent one, as
/// <see cref="IppConnectionHandler"/> saw it: SharpIppNext keeps only the status of a refusal, not its headers
/// (ADR 0094).
/// </summary>
internal sealed class AccessTokenChallengeException : Exception
{
	/// <summary>
	/// Initialises a new instance of the <see cref="AccessTokenChallengeException"/> class.
	/// </summary>
	public AccessTokenChallengeException()
		: base("The printer asked only for an access token, and none was sent.")
	{
	}
}
