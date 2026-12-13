namespace Latiprimere.Ipp.Discovery;

/// <summary>
/// What a search for a printer by UUID found (ADR 0036).
/// </summary>
/// <param name="Printer">The printer announcing the UUID, preferring plain IPP over IPPS; or <see langword="null"/>
/// if none announced it.</param>
/// <param name="Hosts">Every host announcing the UUID during the search, over IPP or IPPS. More than one means
/// another host on the network claims to be the printer, or the printer moved while it was searched for, so which
/// is the printer can't be told.</param>
internal sealed record UuidSearchResult(DiscoveredIppPrinter? Printer, IReadOnlyList<string> Hosts)
{
	/// <summary>
	/// Gets a result that found nothing.
	/// </summary>
	public static UuidSearchResult None { get; } = new UuidSearchResult(null, []);

	/// <summary>
	/// Gets a value indicating whether more than one host announced the UUID.
	/// </summary>
	public bool IsDisputed
	{
		get
		{
			return this.Hosts.Count > 1;
		}
	}
}
