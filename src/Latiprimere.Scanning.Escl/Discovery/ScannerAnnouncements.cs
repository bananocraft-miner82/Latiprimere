namespace Latiprimere.Scanning.Escl.Discovery;

/// <summary>
/// Turns DNS-SD announcements into scanners. The keys are those scanners announce (docs/scanning-sources.md).
/// </summary>
/// <remarks>
/// Announcements come from anyone on the network, so one without a usable address is left out, not thrown about.
/// </remarks>
internal static class ScannerAnnouncements
{
	/// <summary>The service type of a scanner reached over plain HTTP.</summary>
	internal const string PlainServiceType = "_uscan._tcp";

	/// <summary>The service type of a scanner reached over HTTPS.</summary>
	internal const string SecureServiceType = "_uscans._tcp";

	/// <summary>
	/// Turns announcements into scanners, one for each name and address, with its HTTPS address beside its plain one.
	/// </summary>
	/// <param name="services">The announcements.</param>
	/// <returns>The scanners.</returns>
	internal static List<DiscoveredScanner> ToScanners(IEnumerable<DnsSdService> services)
	{
		List<DiscoveredScanner> all = services
			.OrderBy(ScannerAnnouncements.IsSecure)
			.ThenBy(service => service.Instance.Length)
			.Select(ScannerAnnouncements.TryRead)
			.OfType<DiscoveredScanner>()
			.ToList();

		return all
			.DistinctBy(scanner => scanner.InstanceName, StringComparer.OrdinalIgnoreCase)
			.DistinctBy(scanner => scanner.ScannerUri)
			.Select(scanner => scanner.ScannerUri.Scheme == "https" ? scanner : scanner with
			{
				SecureUri = all.Find(other => ScannerAnnouncements.IsSecureAddressOf(other, scanner))?.ScannerUri
			})
			.ToList();
	}

	/// <summary>
	/// Finds the scanner with a name.
	/// </summary>
	/// <param name="services">The announcements.</param>
	/// <param name="instanceName">The name.</param>
	/// <returns>The scanner, or <see langword="null"/>.</returns>
	internal static DiscoveredScanner? Find(IEnumerable<DnsSdService> services, string instanceName)
	{
		return ScannerAnnouncements.ToScanners(services.Where(service => ScannerAnnouncements.HasName(service, instanceName))).FirstOrDefault();
	}

	/// <summary>
	/// Tells whether an announcement ends the search for a scanner.
	/// </summary>
	/// <param name="service">The announcement.</param>
	/// <param name="instanceName">The scanner's name.</param>
	/// <param name="needsHttps">Whether its HTTPS address is wanted, not its plain one.</param>
	/// <returns>Whether it is a usable one of the kind wanted.</returns>
	internal static bool EndsSearch(DnsSdService service, string instanceName, bool needsHttps)
	{
		return ScannerAnnouncements.HasName(service, instanceName)
			   && ScannerAnnouncements.IsSecure(service) == needsHttps
			   && ScannerAnnouncements.TryRead(service) is not null;
	}

	/// <summary>
	/// Reads an announcement.
	/// </summary>
	/// <param name="service">The announcement.</param>
	/// <returns>The scanner, or <see langword="null"/> without a usable address.</returns>
	private static DiscoveredScanner? TryRead(DnsSdService service)
	{
		Dictionary<string, string> txt = DnsSdText.Parse(service.Txt);
		string path = DnsSdText.NullIfBlank(txt.GetValueOrDefault("rs")) ?? EsclAddress.DefaultPath;
		Uri? uri = DnsSdAddress.TryCreateUri(service, ScannerAnnouncements.IsSecure(service) ? "https" : "http", path);

		if (uri is null)
		{
			return null;
		}

		return new DiscoveredScanner
		{
			InstanceName = service.Instance,
			ScannerUri   = EsclAddress.Normalize(uri),
			MakeAndModel = DnsSdText.NullIfBlank(txt.GetValueOrDefault("ty")),
			Location     = DnsSdText.NullIfBlank(txt.GetValueOrDefault("note")),
			Uuid         = DnsSdText.NormalizeUuid(txt.GetValueOrDefault("UUID"))
		};
	}

	/// <summary>
	/// Tells whether an announcement is of an HTTPS address.
	/// </summary>
	/// <param name="service">The announcement.</param>
	/// <returns>Whether it is.</returns>
	private static bool IsSecure(DnsSdService service)
	{
		return service.ServiceType.StartsWith(ScannerAnnouncements.SecureServiceType, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Tells whether an announcement has a name.
	/// </summary>
	/// <param name="service">The announcement.</param>
	/// <param name="instanceName">The name.</param>
	/// <returns>Whether it has, without regard to case, as DNS compares them.</returns>
	private static bool HasName(DnsSdService service, string instanceName)
	{
		return string.Equals(service.Instance, instanceName, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Tells whether an HTTPS announcement is the same scanner's as a plain one. A name belongs to one service type, so
	/// anyone may announce the other under it: the host must be the same, and the UUID not another.
	/// </summary>
	/// <param name="secure">The other announcement.</param>
	/// <param name="plain">The plain one.</param>
	/// <returns>Whether it is.</returns>
	private static bool IsSecureAddressOf(DiscoveredScanner secure, DiscoveredScanner plain)
	{
		return secure.ScannerUri.Scheme == "https"
			   && string.Equals(secure.InstanceName, plain.InstanceName, StringComparison.OrdinalIgnoreCase)
			   && string.Equals(secure.ScannerUri.Host, plain.ScannerUri.Host, StringComparison.OrdinalIgnoreCase)
			   && (secure.Uuid is null || plain.Uuid is null || secure.Uuid == plain.Uuid);
	}
}
