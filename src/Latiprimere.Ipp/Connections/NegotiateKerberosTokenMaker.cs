using System.Net;
using System.Net.Security;
using System.Runtime.InteropServices;

namespace Latiprimere.Ipp.Connections;

/// <summary>
/// Makes Kerberos tokens with the system's Kerberos, through <see cref="NegotiateAuthentication"/>: SSPI on Windows,
/// GSSAPI on Linux and macOS (ADR 0086).
/// </summary>
internal sealed class NegotiateKerberosTokenMaker : IKerberosTokenMaker
{
	/// <summary>
	/// The package that makes the tokens. Kerberos, not Negotiate: SPNEGO could fall back to NTLM without anyone
	/// noticing, and cupsd takes a Kerberos token without SPNEGO around it (KB-1).
	/// </summary>
	private const string Package = "Kerberos";

	/// <summary>
	/// The GSSAPI library .NET loads on Linux.
	/// </summary>
	private const string LinuxLibrary = "libgssapi_krb5.so.2";

	/// <summary>
	/// Gets the one instance, as the class keeps no state.
	/// </summary>
	public static NegotiateKerberosTokenMaker Instance { get; } = new NegotiateKerberosTokenMaker();

	/// <inheritdoc/>
	public NegotiateAuthenticationStatusCode MakeToken(string servicePrincipalName, NetworkCredential? credentials, out byte[]? token)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(servicePrincipalName);

		// Mutual authentication isn't asked for, as cupsd never answers with a token (KB-1). Nothing is signed or
		// sealed with the context: TLS protects the request, when it's on. No delegation (ADR 0086)
		NegotiateAuthenticationClientOptions options = new NegotiateAuthenticationClientOptions
		{
			Package                     = NegotiateKerberosTokenMaker.Package,
			Credential                  = credentials ?? CredentialCache.DefaultNetworkCredentials,
			TargetName                  = servicePrincipalName,
			RequireMutualAuthentication = false,
			RequiredProtectionLevel     = ProtectionLevel.None
		};

		// A context for one request: the server's replay cache takes each token only once (KB-1). The system's
		// Kerberos keeps the service ticket, so after the first only the token is made, with no round trip
		using NegotiateAuthentication authentication = new NegotiateAuthentication(options);

		token = authentication.GetOutgoingBlob(ReadOnlySpan<byte>.Empty, out NegotiateAuthenticationStatusCode status);

		// Without the library, only the first context in the process throws; every later one answers Unsupported
		// (KB-3). Report those the same way
		if (status == NegotiateAuthenticationStatusCode.Unsupported && NegotiateKerberosTokenMaker.IsLinuxLibraryMissing())
		{
			throw new DllNotFoundException(NegotiateKerberosTokenMaker.LinuxLibrary);
		}

		return status;
	}

	/// <summary>
	/// Checks whether this is Linux without the GSSAPI library.
	/// </summary>
	/// <returns><see langword="true"/> when the library can't be loaded.</returns>
	private static bool IsLinuxLibraryMissing()
	{
		if (!OperatingSystem.IsLinux())
		{
			return false;
		}

		if (!NativeLibrary.TryLoad(NegotiateKerberosTokenMaker.LinuxLibrary, out IntPtr handle))
		{
			return true;
		}

		NativeLibrary.Free(handle);

		return false;
	}
}
