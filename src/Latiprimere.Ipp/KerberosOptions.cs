namespace Latiprimere.Ipp;

/// <summary>
/// Turns on Kerberos authentication: a Kerberos token sent with every request, for the identity the process already
/// has or one got from a user name and password (ADR 0086).
/// </summary>
/// <remarks>
/// <para>
/// The token goes in an HTTP <c>Authorization: Negotiate</c> header, made fresh for each request, so the document is
/// still sent only once. Only Kerberos is used, never NTLM: a server that takes only NTLM refuses the requests with a
/// <see cref="PrintAuthenticationException"/>.
/// </para>
/// <para>
/// The identity is the process's own unless a user name and password are also given: on Windows, the user signed in
/// to the domain; on Linux and macOS, the ticket in the cache that <c>kinit</c> or a keytab fills
/// (<c>KRB5CCNAME</c>, <c>KRB5_CLIENT_KTNAME</c>). Linux needs the GSSAPI library, from the <c>libgssapi-krb5-2</c>
/// package on Debian and Ubuntu, or <c>krb5-libs</c> on Fedora and RHEL.
/// </para>
/// </remarks>
public sealed class KerberosOptions
{
	private string? servicePrincipalName; // Backs ServicePrincipalName

	/// <summary>
	/// Gets or sets the server's service principal, such as <c>HTTP/print.example.com</c>, or
	/// <see langword="null"/>, the default, for <c>HTTP/</c> followed by the host name in the server's or the
	/// printer's address.
	/// </summary>
	/// <remarks>
	/// Kerberos names a server by its host name, not its address. Set this when the address is an IP address or a
	/// <c>.local</c> name, or when the server's principal has another name, as behind an alias. A realm can follow
	/// it, as in <c>HTTP/print.example.com@EXAMPLE.COM</c>; without one, the realm comes from the system's Kerberos
	/// settings.
	/// </remarks>
	/// <exception cref="ArgumentException">The value is empty or white space, or has no <c>/</c> between a service
	/// and a host.</exception>
	public string? ServicePrincipalName
	{
		get
		{
			return this.servicePrincipalName;
		}

		set
		{
			if (value is not null)
			{
				Connections.KerberosAuthentication.ValidateServicePrincipalName(value, nameof(value));
			}

			this.servicePrincipalName = value;
		}
	}
}
