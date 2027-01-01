namespace Latiprimere;

/// <summary>
/// The types of DNS record a search for devices needs, by their numbers (RFC 1035, RFC 2782 and RFC 3596).
/// </summary>
internal enum DnsRecordType
{
	/// <summary>A host's IPv4 address.</summary>
	A = 1,

	/// <summary>A pointer to another name: from a service type to a service of that type.</summary>
	Ptr = 12,

	/// <summary>A service's details, as <c>key=value</c> entries.</summary>
	Txt = 16,

	/// <summary>A host's IPv6 address.</summary>
	Aaaa = 28,

	/// <summary>A service's host and port.</summary>
	Srv = 33
}
