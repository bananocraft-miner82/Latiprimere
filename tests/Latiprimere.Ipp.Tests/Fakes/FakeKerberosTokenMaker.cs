using System.Net;
using System.Net.Security;
using Latiprimere.Ipp.Connections;

namespace Latiprimere.Ipp.Tests.Fakes;

/// <summary>
/// Makes Kerberos tokens without a realm: a different token each time, or the status or exception it is given.
/// </summary>
internal sealed class FakeKerberosTokenMaker : IKerberosTokenMaker
{
	private readonly NegotiateAuthenticationStatusCode status; // The status every call answers
	private readonly Exception? exception;                     // Thrown by every call instead, when set

	/// <summary>
	/// Initialises a new instance of the <see cref="FakeKerberosTokenMaker"/> class.
	/// </summary>
	/// <param name="status">The status every call answers; with <see cref="NegotiateAuthenticationStatusCode.Completed"/>
	/// or <see cref="NegotiateAuthenticationStatusCode.ContinueNeeded"/>, a token comes with it.</param>
	/// <param name="exception">Thrown by every call instead, or <see langword="null"/>.</param>
	public FakeKerberosTokenMaker
	(
		NegotiateAuthenticationStatusCode status = NegotiateAuthenticationStatusCode.Completed,
		Exception? exception = null
	)
	{
		this.status = status;
		this.exception = exception;
	}

	/// <summary>
	/// Gets how many tokens were asked for.
	/// </summary>
	public int Calls { get; private set; }

	/// <summary>
	/// Gets the principal the last token was asked for.
	/// </summary>
	public string? LastServicePrincipalName { get; private set; }

	/// <summary>
	/// Gets the credentials the last token was asked for with.
	/// </summary>
	public NetworkCredential? LastCredentials { get; private set; }

	/// <inheritdoc/>
	public NegotiateAuthenticationStatusCode MakeToken(string servicePrincipalName, NetworkCredential? credentials, out byte[]? token)
	{
		this.Calls++;
		this.LastServicePrincipalName = servicePrincipalName;
		this.LastCredentials = credentials;

		if (this.exception is not null)
		{
			throw this.exception;
		}

		token = this.status is NegotiateAuthenticationStatusCode.Completed or NegotiateAuthenticationStatusCode.ContinueNeeded
			? FakeKerberosTokenMaker.CreateToken(this.Calls)
			: null;

		return this.status;
	}

	/// <summary>
	/// Gets the token a call makes, as the tests expect it in the header.
	/// </summary>
	/// <param name="call">The call's number, from 1.</param>
	/// <returns>The token, base64-encoded.</returns>
	public static string GetExpectedToken(int call)
	{
		return Convert.ToBase64String(FakeKerberosTokenMaker.CreateToken(call));
	}

	/// <summary>
	/// Creates a call's token: different for every call, as the system's Kerberos makes them.
	/// </summary>
	/// <param name="call">The call's number.</param>
	/// <returns>The token.</returns>
	private static byte[] CreateToken(int call)
	{
		return System.Text.Encoding.ASCII.GetBytes($"kerberos-token-{call}");
	}
}
