using System.Net;

namespace Latiprimere;

/// <summary>
/// What a DNS reply said, of the kinds of record a search for devices needs.
/// </summary>
internal sealed class DnsReply
{
	/// <summary>Gets the services named, each with the name that points to it: its service type.</summary>
	public List<(DnsName ServiceType, DnsName Service)> Pointers { get; } = [];

	/// <summary>Gets each service's host and port. The first is kept if a service has several.</summary>
	public Dictionary<DnsName, (DnsName Host, int Port)> Locations { get; } = [];

	/// <summary>Gets each service's details. The first are kept if a service has several.</summary>
	public Dictionary<DnsName, IReadOnlyList<string>> Texts { get; } = [];

	/// <summary>Gets each host's addresses, in the order given.</summary>
	public Dictionary<DnsName, List<IPAddress>> Addresses { get; } = [];
}
