using System.Net;
using System.Net.Sockets;

namespace Latiprimere;

/// <summary>
/// Turns the address in a DNS-SD announcement into a URI, for a device the announcement may name (ADR 0058, ADR 0060).
/// </summary>
internal static class DnsSdAddress
{
	/// <summary>
	/// Builds a device's URI from its announcement.
	/// </summary>
	/// <param name="service">The announcement.</param>
	/// <param name="scheme">The scheme, such as <c>ipp</c> or <c>https</c>.</param>
	/// <param name="resourcePath">The resource path, with or without a leading slash.</param>
	/// <returns>The URI, or <see langword="null"/> if the announcement has no usable address or port, or they don't
	/// make a URI with exactly that host and port.</returns>
	internal static Uri? TryCreateUri(DnsSdService service, string scheme, string resourcePath)
	{
		ArgumentNullException.ThrowIfNull(service);
		ArgumentNullException.ThrowIfNull(scheme);
		ArgumentNullException.ThrowIfNull(resourcePath);

		string? host = DnsSdAddress.ChooseHost(service);

		return host is null || service.Port <= 0 || service.Port > ushort.MaxValue
			? null
			: DnsSdAddress.TryCreateUri(scheme, host, service.Port, resourcePath);
	}

	/// <summary>
	/// Builds a device's URI from an announcement's parts.
	/// </summary>
	/// <param name="scheme">The scheme, such as <c>ipp</c> or <c>https</c>.</param>
	/// <param name="host">The address or host name.</param>
	/// <param name="port">The port.</param>
	/// <param name="resourcePath">The resource path, with or without a leading slash.</param>
	/// <returns>The URI, or <see langword="null"/> if the parts don't make one with exactly that host and port.</returns>
	/// <remarks>
	/// UriBuilder throws for some host names, such as one with a space. For others, .NET 10's quietly makes a URI
	/// to a different host: <c>evil.example/x?</c>, <c>a@b.local</c> and <c>bad/host.local</c> become hosts
	/// <c>evil.example</c>, <c>b.local</c> and <c>bad</c>, without the port, where .NET 11's throws. So the result is
	/// only kept if its host and port are the ones announced.
	/// </remarks>
	private static Uri? TryCreateUri(string scheme, string host, int port, string resourcePath)
	{
		Uri uri;

		try
		{
			uri = new UriBuilder(scheme, host, port, "/" + resourcePath.TrimStart('/')).Uri;
		}
		catch (Exception exception) when (exception is UriFormatException or ArgumentException)
		{
			// .NET 11's UriBuilder rejects such a host with ArgumentException; .NET 10's accepts it, see below
			return null;
		}

		bool isAsAnnounced = string.Equals(uri.Host, host, StringComparison.OrdinalIgnoreCase)
							 && uri.Port == port;

		return isAsAnnounced ? uri : null;
	}

	/// <summary>
	/// Chooses the host to put in the device's URI: an IPv4 address if there is one, then an IPv6 address that isn't
	/// link-local, because either works on every platform without mDNS name resolution; then an IPv4 address the device
	/// gave itself; otherwise the announced <c>.local</c> host name, such as <c>printer.local</c>.
	/// </summary>
	/// <param name="service">The announcement.</param>
	/// <returns>The host, with an IPv6 address in brackets as a URI has it; or <see langword="null"/> if there is
	/// none.</returns>
	/// <remarks>
	/// <para>
	/// IPv6 link-local addresses are avoided because they need a scope identifier that is only valid on this machine.
	/// An IPv6 address comes into play when the announcement reached this machine over IPv6 only: Avahi, for one,
	/// doesn't put IPv4 addresses in its answers over IPv6.
	/// </para>
	/// <para>
	/// A device that is given no IPv4 address makes one up, in <c>169.254.0.0/16</c>, which a machine that has been given
	/// one usually can't reach. An HP ENVY 5540 announced such an address beside IPv6 ones that worked (ADR 0091), so it
	/// comes after them; two devices joined by a cable, with nothing to give them addresses, have only these.
	/// </para>
	/// <para>
	/// Addresses no device on the network has, such as loopback or a cloud metadata service's, are never used, nor
	/// is the name <c>localhost</c> (<see cref="PrinterAddressRules"/>, ADR 0058). An announcement that
	/// gives only such addresses gives no host, rather than its name, which could resolve to the same.
	/// </para>
	/// <para>
	/// The name is used only if it is a <c>.local</c> name, as a device announced over multicast DNS has. The
	/// connector holds a <c>.local</c> name's addresses to the same rules every time it resolves one, so its owner
	/// can't point it elsewhere later; a name in any other domain would be resolved by unicast DNS without that check,
	/// to an address such as <c>127.0.0.1</c> or <c>169.254.169.254</c> (ADR 0060).
	/// </para>
	/// </remarks>
	private static string? ChooseHost(DnsSdService service)
	{
		IPAddress? ipv4 = service.Addresses
			.Where(address => address.AddressFamily == AddressFamily.InterNetwork && PrinterAddressRules.CanBePrinter(address))
			.OrderBy(DnsSdAddress.IsSelfAssigned)
			.FirstOrDefault();

		if (ipv4 is not null && !DnsSdAddress.IsSelfAssigned(ipv4))
		{
			return ipv4.ToString();
		}

		IPAddress? ipv6 = service.Addresses.FirstOrDefault
		(
			address => DnsSdAddress.IsRoutableIpv6(address) && PrinterAddressRules.CanBePrinter(address)
		);

		if (ipv6 is not null)
		{
			return $"[{ipv6}]";
		}

		if (ipv4 is not null)
		{
			return ipv4.ToString();
		}

		// An announcement that named an address no device has is refused outright
		if (service.Addresses.Any(address => !PrinterAddressRules.CanBePrinter(address)))
		{
			return null;
		}

		string? hostname = string.IsNullOrWhiteSpace(service.Hostname) ? null : service.Hostname.TrimEnd('.');

		// Only a .local name, whose addresses are held to the rules each time it is resolved to connect. Any other
		// name would be resolved by unicast DNS, unchecked, to whatever its owner chose (ADR 0060)
		return hostname is not null
			   && PrinterAddressRules.IsMulticastDnsName(hostname)
			   && PrinterAddressRules.CanBePrinterHost(hostname)
			? hostname
			: null;
	}

	/// <summary>
	/// Tells whether an IPv4 address is one the device made up (RFC 3927), as nothing gave it one.
	/// </summary>
	/// <param name="address">The IPv4 address.</param>
	/// <returns>Whether it is in <c>169.254.0.0/16</c>.</returns>
	private static bool IsSelfAssigned(IPAddress address)
	{
		return address.GetAddressBytes() is [169, 254, _, _];
	}

	/// <summary>
	/// Tells whether an address is IPv6 and usable without a scope: not link-local, multicast or a mapped IPv4
	/// address.
	/// </summary>
	/// <param name="address">The address.</param>
	/// <returns><see langword="true"/> if it can go in a URI as it is.</returns>
	private static bool IsRoutableIpv6(IPAddress address)
	{
		return address.AddressFamily == AddressFamily.InterNetworkV6
			   && !address.IsIPv6LinkLocal
			   && !address.IsIPv6Multicast
			   && !address.IsIPv4MappedToIPv6
			   && address.ScopeId == 0;
	}
}
