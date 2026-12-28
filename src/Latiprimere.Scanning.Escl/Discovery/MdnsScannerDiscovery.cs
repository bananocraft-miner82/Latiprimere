namespace Latiprimere.Scanning.Escl.Discovery;

/// <summary>
/// Finds scanners over multicast DNS.
/// </summary>
internal sealed class MdnsScannerDiscovery : IScannerDiscovery
{
	/// <summary>The service types browsed for.</summary>
	private static readonly string[] ServiceTypes = [ScannerAnnouncements.PlainServiceType, ScannerAnnouncements.SecureServiceType];

	/// <inheritdoc/>
	public async Task<IReadOnlyList<DiscoveredScanner>> DiscoverAsync(TimeSpan duration, CancellationToken cancellationToken)
	{
		AnnouncementCollector collector = new AnnouncementCollector();
		await DnsSdBrowser.BrowseAsync(MdnsScannerDiscovery.ServiceTypes, collector, duration, stopsWhenFound: false, cancellationToken).ConfigureAwait(false);

		return ScannerAnnouncements.ToScanners(collector.GetServices());
	}

	/// <inheritdoc/>
	public async Task<DiscoveredScanner?> ResolveAsync(string instanceName, bool needsHttps, TimeSpan timeout, CancellationToken cancellationToken)
	{
		AnnouncementCollector collector = new AnnouncementCollector(service => ScannerAnnouncements.EndsSearch(service, instanceName, needsHttps));
		await DnsSdBrowser.BrowseAsync(MdnsScannerDiscovery.ServiceTypes, collector, timeout, stopsWhenFound: true, cancellationToken).ConfigureAwait(false);

		return ScannerAnnouncements.Find(collector.GetServices(), instanceName);
	}
}
