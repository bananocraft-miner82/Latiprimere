namespace Latiprimere;

/// <summary>
/// One question to ask over multicast DNS.
/// </summary>
/// <param name="Name">The name asked about.</param>
/// <param name="Type">The type of record wanted.</param>
internal sealed record DnsQuestion(DnsName Name, DnsRecordType Type);
