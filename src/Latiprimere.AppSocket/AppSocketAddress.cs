using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;

namespace Latiprimere.AppSocket;

/// <summary>
/// A printer's address, from a <c>socket://host[:port]</c> URI, and the identifier made from it.
/// </summary>
internal sealed record AppSocketAddress
{
	/// <summary>The URI scheme of an address, as CUPS writes it, and the start of every printer identifier.</summary>
	internal const string Scheme = "socket";

	/// <summary>
	/// Gets the printer's identifier: the address with the host in lower case and the port written out, such as
	/// <c>socket://192.168.1.30:9100</c> or <c>socket://[fe80::1]:9100</c>.
	/// </summary>
	public required string Id { get; init; }

	/// <summary>
	/// Gets the host to connect to: a name, or an address with no brackets.
	/// </summary>
	public required string Host { get; init; }

	/// <summary>
	/// Gets the port to connect to.
	/// </summary>
	public required int Port { get; init; }

	/// <summary>
	/// Gets the host and port as shown to people, such as <c>192.168.1.30:9100</c>.
	/// </summary>
	public required string DisplayName { get; init; }

	/// <summary>
	/// Gets where to connect.
	/// </summary>
	public DnsEndPoint EndPoint
	{
		get
		{
			return new DnsEndPoint(this.Host, this.Port);
		}
	}

	/// <summary>
	/// Reads an address, if it is a <c>socket://host[:port]</c> URI with nothing else in it.
	/// </summary>
	/// <param name="uri">The URI.</param>
	/// <param name="address">The address, or <see langword="null"/> if the URI isn't one.</param>
	/// <returns>Whether the URI is an address.</returns>
	public static bool TryParse(Uri? uri, [NotNullWhen(true)] out AppSocketAddress? address)
	{
		address = null;

		if (uri is null || !uri.IsAbsoluteUri || !string.Equals(uri.Scheme, AppSocketAddress.Scheme, StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}

		// A path, query, fragment or credentials would be ignored, so are refused rather than silently dropped
		bool hasExtras = uri.AbsolutePath is not ("" or "/")
						|| uri.Query.Length > 0
						|| uri.Fragment.Length > 0
						|| uri.UserInfo.Length > 0;

		if (hasExtras || uri.Host.Length == 0)
		{
			return false;
		}

		int port = uri.IsDefaultPort || uri.Port < 0 ? AppSocketOptions.DefaultPort : uri.Port;

		if (port is < 1 or > 65535)
		{
			return false;
		}

		// Uri.Host keeps an IPv6 address's brackets, as an identifier needs; DnsSafeHost drops them, as a connection needs
		string hostAndPort = string.Create(CultureInfo.InvariantCulture, $"{uri.Host.ToLowerInvariant()}:{port}");

		address = new AppSocketAddress
		{
			Id          = $"{AppSocketAddress.Scheme}://{hostAndPort}",
			Host        = uri.DnsSafeHost,
			Port        = port,
			DisplayName = hostAndPort
		};

		return true;
	}

	/// <summary>
	/// Reads an address from a printer identifier, if it is one.
	/// </summary>
	/// <param name="printerId">The identifier.</param>
	/// <param name="address">The address, or <see langword="null"/> if the identifier isn't one.</param>
	/// <returns>Whether the identifier is an address.</returns>
	public static bool TryParse(string? printerId, [NotNullWhen(true)] out AppSocketAddress? address)
	{
		address = null;

		if (printerId is null || !printerId.StartsWith(AppSocketAddress.Scheme + "://", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}

		return Uri.TryCreate(printerId, UriKind.Absolute, out Uri? uri) && AppSocketAddress.TryParse(uri, out address);
	}
}
