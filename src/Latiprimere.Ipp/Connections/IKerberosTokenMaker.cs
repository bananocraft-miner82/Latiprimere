using System.Net;
using System.Net.Security;

namespace Latiprimere.Ipp.Connections;

/// <summary>
/// Makes one Kerberos token, so <see cref="KerberosAuthentication"/>'s rules can be tested without a realm.
/// </summary>
internal interface IKerberosTokenMaker
{
	/// <summary>
	/// Makes the first, and for HTTP the only, token of a Kerberos exchange with a server.
	/// </summary>
	/// <param name="servicePrincipalName">The server's principal, such as <c>HTTP/print.example.com</c>.</param>
	/// <param name="credentials">The user name and password to get a ticket with, or <see langword="null"/> for
	/// the process's own identity.</param>
	/// <param name="token">The token, or <see langword="null"/> when none was made.</param>
	/// <returns>How it went: <see cref="NegotiateAuthenticationStatusCode.Completed"/> or
	/// <see cref="NegotiateAuthenticationStatusCode.ContinueNeeded"/> with a token, otherwise why there is
	/// none.</returns>
	/// <exception cref="TypeInitializationException">The system's GSSAPI library couldn't be loaded, on Linux.</exception>
	/// <exception cref="DllNotFoundException">The same, for every token after the first in the process, which .NET
	/// answers with <see cref="NegotiateAuthenticationStatusCode.Unsupported"/>.</exception>
	NegotiateAuthenticationStatusCode MakeToken(string servicePrincipalName, NetworkCredential? credentials, out byte[]? token);
}
